#requires -Version 7
<#
.SYNOPSIS
    Boots the kernel ISO in QEMU and checks that it starts and executes typed commands.
.DESCRIPTION
    1. "cosmos run --headless" must reach the ready line on the serial port without a fault.
    2. The same ISO is started in QEMU with a QMP socket, which "cosmos run" does not offer.
       The script types commands on the virtual keyboard, compares the exit codes the kernel
       reports on the serial port, saves two screenshots and turns the machine off.
    3. In another machine it starts the desktop and uses it with the virtual mouse and keyboard.
    Build the ISO first: cosmos build -p src/TheSailOS.Kernel -a x64
.EXAMPLE
    tools/Test-Kernel.ps1 -Show
#>
[CmdletBinding()]
param(
    # Shows the QEMU window during the second part.
    [switch] $Show,
    # whpx is much faster but needs the Windows Hypervisor Platform.
    [ValidateSet('tcg', 'whpx')]
    [string] $Accelerator = 'tcg',
    [int] $TimeoutSeconds = 60,
    # Runs only a long session on the desktop: constant clicks, typing, scrolling and theme changes.
    [int] $SoakMinutes = 0,
    # Little memory makes the garbage collector work.
    [int] $MemoryMB = 1024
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

# Starts the ISO in its own machine and waits until the kernel is ready.
function Start-Machine([string] $Name) {
    $log = Join-Path $artifacts "$Name.log"
    Remove-Item $log -ErrorAction SilentlyContinue
    $listener = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, 0)
    $listener.Start(); $port = $listener.LocalEndpoint.Port; $listener.Stop()

    $display = if ($Show) { 'sdl' } else { 'none' }
    # The Windows hypervisor cannot run the newest instructions of "max" or emulate the interrupt controller for us.
    $accel, $cpu = if ($Accelerator -eq 'whpx') { 'whpx,kernel-irqchip=off', 'qemu64' } else { 'tcg', 'max' }
    $process = Start-Process (Join-Path $qemuHome 'bin/qemu-system-x86_64.exe') -PassThru -NoNewWindow -ArgumentList @(
        '-L', "`"$qemuHome/share/qemu`"", '-M', 'q35', '-accel', $accel, '-cpu', $cpu, '-m', "${MemoryMB}M"
        '-drive', "file=`"$iso`",if=none,id=cd,format=raw,readonly=on", '-device', 'ide-cd,drive=cd,bootindex=0'
        '-no-reboot', '-display', $display, '-serial', "file:`"$log`"", '-qmp', "tcp:127.0.0.1:$port,server=on,wait=off")
    $machine = @{ Process = $process; Log = $log; Qmp = $null; X = 0; Y = 0 }
    try {
        $machine.Qmp = Connect-Qmp $port
        [void](Wait-SerialLog $log { param($text) $text -match $readyPattern } 'the ready line' $process)
        $machine
    }
    catch {
        Stop-Machine $machine
        throw
    }
}

function Stop-Machine($Machine) {
    if ($Machine.Qmp) { $Machine.Qmp.Client.Dispose() }
    if (-not $Machine.Process.HasExited) { $Machine.Process.Kill() }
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
    $bootScreenshot = Join-Path $artifacts 'boot.png'
    $shellScreenshot = Join-Path $artifacts 'shell.png'
    Remove-Item $bootScreenshot, $shellScreenshot -ErrorAction SilentlyContinue
    $machine = Start-Machine 'shell'
    $log = $machine.Log; $qmp = $machine.Qmp; $process = $machine.Process
    try {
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
        Stop-Machine $machine
    }
}

function Move-Pointer($Machine, [int] $X, [int] $Y) {
    # The mouse is relative: large movements are sent in steps that fit into one PS/2 packet.
    while ($Machine.X -ne $X -or $Machine.Y -ne $Y) {
        $dx = [Math]::Clamp($X - $Machine.X, -100, 100)
        $dy = [Math]::Clamp($Y - $Machine.Y, -100, 100)
        Invoke-Qmp $Machine.Qmp 'input-send-event' @{ events = @(
                @{ type = 'rel'; data = @{ axis = 'x'; value = $dx } }, @{ type = 'rel'; data = @{ axis = 'y'; value = $dy } }) }
        $Machine.X += $dx; $Machine.Y += $dy
        Start-Sleep -Milliseconds 40
    }
}

function Send-Click($Machine, [int] $X, [int] $Y) {
    Move-Pointer $Machine $X $Y
    Start-Sleep -Milliseconds 200
    foreach ($down in $true, $false) {
        Invoke-Qmp $Machine.Qmp 'input-send-event' @{ events = @(@{ type = 'btn'; data = @{ button = 'left'; down = $down } }) }
        Start-Sleep -Milliseconds 250
    }
}

function Test-Desktop {
    $machine = Start-Machine 'desktop'
    $wait = { param($pattern, $what) Wait-SerialLog $machine.Log { param($text) $text -match $pattern }.GetNewClosure() $what $machine.Process }
    try {
        Send-Text $machine.Qmp "desktop`n"
        $seconds = & $wait 'desktop started in \d+ ms' 'the desktop'
        "PASS  desktop started in {0:F1} s" -f $seconds
        Start-Sleep -Seconds 2
        Save-Screenshot $machine.Qmp (Join-Path $artifacts 'desktop-start.png')

        # The kernel puts the pointer in the middle of the 1280x800 screen.
        $machine.X = 640; $machine.Y = 400
        Send-Click $machine 322 154
        [void](& $wait 'desktop clicks=1 ' 'the first click')
        Send-Click $machine 322 154
        [void](& $wait 'desktop clicks=2 ' 'the second click')
        'PASS  the button reacts to the mouse'

        Send-Click $machine 640 202
        Send-Text $machine.Qmp 'captain nemo'
        Start-Sleep -Seconds 1
        Save-Screenshot $machine.Qmp (Join-Path $artifacts 'desktop-typed.png')

        Send-Click $machine 536 154
        [void](& $wait 'desktop clicks=2 dark=False' 'the light theme')
        'PASS  the theme switches'
        Start-Sleep -Seconds 1
        Save-Screenshot $machine.Qmp (Join-Path $artifacts 'desktop-light.png')

        [void](& $wait 'desktop frames=\d+' 'the frame statistics')
        Send-Click $machine 440 154
        [void](& $wait 'exit code 0' 'the return to the shell')
        'PASS  the desktop returns to the shell'
        Select-String -Path $machine.Log -Pattern 'desktop frames=.*' | ForEach-Object { "      $($_.Matches[0].Value)" }
    }
    finally {
        Stop-Machine $machine
    }
}

function Test-Soak {
    $machine = Start-Machine "soak-$Accelerator"
    try {
        Send-Text $machine.Qmp "desktop`n"
        [void](Wait-SerialLog $machine.Log { param($text) $text -match 'desktop started' } 'the desktop' $machine.Process)
        Start-Sleep -Seconds 2
        $machine.X = 640; $machine.Y = 400
        $clicks = 0
        $end = (Get-Date).AddMinutes($SoakMinutes)

        for ($round = 1; (Get-Date) -lt $end; $round++) {
            Send-Click $machine 322 154; $clicks++
            Send-Click $machine 640 202
            Send-Text $machine.Qmp 'sail '
            Move-Pointer $machine 640 (380 + ($round % 4) * 30)
            foreach ($button in 'wheel-down', 'wheel-down', 'wheel-up') {
                foreach ($down in $true, $false) {
                    Invoke-Qmp $machine.Qmp 'input-send-event' @{ events = @(@{ type = 'btn'; data = @{ button = $button; down = $down } }) }
                }
                Start-Sleep -Milliseconds 100
            }
            if ($round % 5 -eq 0) { Send-Click $machine 536 154 }

            $log = Get-Content $machine.Log -Raw
            if ($log -cmatch $faultPattern) { throw "Kernel fault after $round rounds: '$($Matches[0])'. See $($machine.Log)" }
            if ($machine.Process.HasExited) { throw "The virtual machine exited after $round rounds. See $($machine.Log)" }
        }

        Start-Sleep -Seconds 6
        Save-Screenshot $machine.Qmp (Join-Path $artifacts "soak-$Accelerator.png")
        $log = Get-Content $machine.Log -Raw
        $counted = [int] [regex]::Matches($log, 'desktop clicks=(\d+)')[-1].Groups[1].Value
        $reports = [regex]::Matches($log, 'desktop frames=(\d+) average=([\d.]+) ms max=([\d.]+) ms memory=(\d+) MiB collections=(\d+)')
        $frames = ($reports | ForEach-Object { [int] $_.Groups[1].Value } | Measure-Object -Sum).Sum
        "PASS  $SoakMinutes min ($Accelerator, $MemoryMB MB): $round rounds, $frames frames, $counted of $clicks clicks counted"
        '      first: ' + $reports[0].Value
        '      last:  ' + $reports[-1].Value
        '      slowest frame: {0} ms, most memory: {1} MiB' -f `
            ($reports | ForEach-Object { [double]::Parse($_.Groups[3].Value, [cultureinfo]::InvariantCulture) } | Measure-Object -Maximum).Maximum,
            ($reports | ForEach-Object { [int] $_.Groups[4].Value } | Measure-Object -Maximum).Maximum
    }
    finally {
        Stop-Machine $machine
    }
}

if ($SoakMinutes -gt 0) {
    Test-Soak
}
else {
    Test-Boot
    Test-Shell
    Test-Desktop
}
