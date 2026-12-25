#requires -Version 7
<#
.SYNOPSIS
    Boots the kernel ISO in QEMU and checks that it starts and executes typed commands.
.DESCRIPTION
    1. "cosmos run --headless" must reach the ready line on the serial port without a fault.
    2. The same ISO is started in QEMU with a QMP socket, which "cosmos run" does not offer.
       The script types commands on the virtual keyboard, compares the exit codes the kernel
       reports on the serial port, saves two screenshots and turns the machine off.
    Build the ISO first: cosmos build -p src/TheSailOS.Kernel -a x64
.EXAMPLE
    tools/Test-Kernel.ps1 -Show
#>
[CmdletBinding()]
param(
    # Shows the QEMU window during the second part.
    [switch] $Show,
    [int] $TimeoutSeconds = 60
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$project = Join-Path $root 'src/TheSailOS.Kernel'
$iso = Join-Path $project 'output-x64/TheSailOS.Kernel.iso'
$artifacts = Join-Path $root 'artifacts'
$qemuHome = Join-Path $env:LOCALAPPDATA 'Cosmos/Tools/qemu'
$readyPattern = '\[TheSailOS\] TheSailOS \S+ ready'
# The messages Cosmos itself prints, compared case-sensitively.
$faultPattern = 'KERNEL PANIC|\*\*\* UNHANDLED EXCEPTION|CPU EXCEPTION: |System halted\.'

if (-not (Test-Path $iso)) { throw "No ISO at $iso. Run: cosmos build -p src/TheSailOS.Kernel -a x64" }
New-Item -ItemType Directory -Force $artifacts | Out-Null

function Wait-SerialLog([string] $Path, [scriptblock] $Condition, [string] $What, [Diagnostics.Process] $Process) {
    $clock = [Diagnostics.Stopwatch]::StartNew()
    while ($clock.Elapsed.TotalSeconds -lt $TimeoutSeconds) {
        $log = [string](Get-Content $Path -Raw -ErrorAction SilentlyContinue)
        if ($log -cmatch $faultPattern) { throw "Kernel fault while waiting for ${What}: '$($Matches[0])'. See $Path" }
        if (& $Condition $log) { return $clock.Elapsed.TotalSeconds }
        if ($Process.HasExited) { throw "The virtual machine exited while waiting for $What. See $Path" }
        Start-Sleep -Milliseconds 200
    }
    throw "Timed out after $TimeoutSeconds s waiting for $What. See $Path"
}

function Test-Boot {
    $log = Join-Path $artifacts 'boot.log'
    Remove-Item $log -ErrorAction SilentlyContinue
    $process = Start-Process cosmos -PassThru -NoNewWindow -RedirectStandardOutput $log `
        -RedirectStandardError (Join-Path $artifacts 'boot.err') `
        -ArgumentList 'run', '-p', "`"$project`"", '-a', 'x64', '--headless'
    try {
        $seconds = Wait-SerialLog $log { param($text) $text -match $readyPattern } 'the ready line' $process
        'PASS  cosmos run: ready in {0:F1} s' -f $seconds
    }
    finally {
        # Ends QEMU too: it is a child of this "cosmos run".
        if (-not $process.HasExited) { $process.Kill($true); $process.WaitForExit() }
    }
}

function Connect-Qmp([int] $Port) {
    for ($attempt = 0; $attempt -lt 50; $attempt++) {
        try { $client = [Net.Sockets.TcpClient]::new('127.0.0.1', $Port); break }
        catch { Start-Sleep -Milliseconds 100 }
    }
    if (-not $client) { throw "QEMU did not open its QMP port $Port" }
    $stream = $client.GetStream()
    $qmp = @{ Client = $client; Reader = [IO.StreamReader]::new($stream); Writer = [IO.StreamWriter]::new($stream) }
    $qmp.Writer.AutoFlush = $true
    [void] $qmp.Reader.ReadLine()
    Invoke-Qmp $qmp 'qmp_capabilities'
    $qmp
}

function Invoke-Qmp($Qmp, [string] $Command, [hashtable] $Arguments = @{}) {
    $Qmp.Writer.WriteLine((@{ execute = $Command; arguments = $Arguments } | ConvertTo-Json -Depth 5 -Compress))
    do { $reply = $Qmp.Reader.ReadLine() | ConvertFrom-Json } while ($reply.event)
    if ($reply.error) { throw "QMP ${Command}: $($reply.error.desc)" }
}

function Send-Text($Qmp, [string] $Text) {
    $named = @{ ' ' = 'spc'; '.' = 'dot'; '/' = 'slash'; '-' = 'minus'; "'" = 'apostrophe'; "`n" = 'ret' }
    foreach ($char in $Text.ToCharArray()) {
        $key = [string] $char
        $codes = if ($key -eq '"') { 'shift', 'apostrophe' }
            elseif ($named.ContainsKey($key)) { , $named[$key] }
            elseif ($key -cmatch '^[a-z0-9]$') { , $key }
            else { throw "No key mapping for '$key'" }
        $keys = @($codes | ForEach-Object { @{ type = 'qcode'; data = $_ } })
        Invoke-Qmp $Qmp 'send-key' @{ keys = $keys; 'hold-time' = 20 }
        Start-Sleep -Milliseconds 45
    }
}

# The QEMU bundled with Cosmos has no PNG support, so it writes a PPM (RGB rows) that is converted here.
function Save-Screenshot($Qmp, [string] $PngPath) {
    $ppmPath = [IO.Path]::ChangeExtension($PngPath, '.ppm')
    Invoke-Qmp $Qmp 'screendump' @{ filename = $ppmPath }
    $bytes = [IO.File]::ReadAllBytes($ppmPath)
    $header = [Text.Encoding]::ASCII.GetString($bytes, 0, 32)
    if ($header -notmatch '^P6\s(\d+)\s(\d+)\s255\s') { throw 'Unexpected screendump format' }
    $width, $height, $offset = [int]$Matches[1], [int]$Matches[2], $Matches[0].Length

    for ($i = $offset; $i -lt $bytes.Length; $i += 3) {
        $red = $bytes[$i]; $bytes[$i] = $bytes[$i + 2]; $bytes[$i + 2] = $red
    }

    Add-Type -AssemblyName System.Drawing
    $bitmap = [Drawing.Bitmap]::new($width, $height, [Drawing.Imaging.PixelFormat]::Format24bppRgb)
    $data = $bitmap.LockBits([Drawing.Rectangle]::new(0, 0, $width, $height), 'WriteOnly', $bitmap.PixelFormat)
    for ($y = 0; $y -lt $height; $y++) {
        [Runtime.InteropServices.Marshal]::Copy(
            $bytes, $offset + $y * $width * 3, [IntPtr]::Add($data.Scan0, $y * $data.Stride), $width * 3)
    }
    $bitmap.UnlockBits($data)
    $bitmap.Save($PngPath, [Drawing.Imaging.ImageFormat]::Png)
    $bitmap.Dispose()
    Remove-Item $ppmPath
}

function Test-Shell {
    $steps = @(
        @{ Line = 'about'; Exit = 0 }
        @{ Line = 'help'; Exit = 0 }
        @{ Line = 'echo "two  spaces" end'; Exit = 0 }
        @{ Line = 'memory'; Exit = 0 }
        @{ Line = 'hlep'; Exit = 127 }
        @{ Line = 'echo "open'; Exit = 2 }
    )
    $log = Join-Path $artifacts 'shell.log'
    $bootScreenshot = Join-Path $artifacts 'boot.png'
    $shellScreenshot = Join-Path $artifacts 'shell.png'
    Remove-Item $log, $bootScreenshot, $shellScreenshot -ErrorAction SilentlyContinue

    $listener = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, 0)
    $listener.Start(); $port = $listener.LocalEndpoint.Port; $listener.Stop()

    $display = if ($Show) { 'sdl' } else { 'none' }
    $process = Start-Process (Join-Path $qemuHome 'bin/qemu-system-x86_64.exe') -PassThru -NoNewWindow -ArgumentList @(
        '-L', "`"$qemuHome/share/qemu`"", '-M', 'q35', '-cpu', 'max', '-m', '512M'
        '-drive', "file=`"$iso`",if=none,id=cd,format=raw,readonly=on", '-device', 'ide-cd,drive=cd,bootindex=0'
        '-no-reboot', '-display', $display, '-serial', "file:`"$log`"", '-qmp', "tcp:127.0.0.1:$port,server=on,wait=off")
    try {
        $qmp = Connect-Qmp $port
        [void](Wait-SerialLog $log { param($text) $text -match $readyPattern } 'the ready line' $process)
        Start-Sleep -Milliseconds 300 # the prompt is drawn just after the ready line
        Save-Screenshot $qmp $bootScreenshot

        for ($i = 0; $i -lt $steps.Count; $i++) {
            Send-Text $qmp "$($steps[$i].Line)`n"
            [void](Wait-SerialLog $log {
                    param($text) [regex]::Matches($text, 'exit code (\d+)').Count -gt $i
                } "the result of '$($steps[$i].Line)'" $process)
            $actual = [int] [regex]::Matches((Get-Content $log -Raw), 'exit code (\d+)')[$i].Groups[1].Value
            if ($actual -ne $steps[$i].Exit) { throw "'$($steps[$i].Line)' returned $actual, expected $($steps[$i].Exit)" }
            "PASS  $($steps[$i].Line) -> $actual"
        }

        Save-Screenshot $qmp $shellScreenshot
        "      screenshots: $bootScreenshot, $shellScreenshot"

        Send-Text $qmp "shutdown`n"
        if (-not $process.WaitForExit($TimeoutSeconds * 1000)) { throw 'shutdown did not turn the machine off' }
        'PASS  shutdown turned the machine off'
    }
    finally {
        if ($qmp) { $qmp.Client.Dispose() }
        if (-not $process.HasExited) { $process.Kill() }
    }
}

Test-Boot
Test-Shell
