#requires -Version 7
<#
.SYNOPSIS
    Boots the kernel ISO in QEMU and checks that it starts and executes typed commands.
.DESCRIPTION
    1. "cosmos run --headless" must reach the ready line on the serial port without a fault.
    2. The same ISO is started in QEMU with a QMP socket, which "cosmos run" does not offer.
       The script types commands on the virtual keyboard, compares the exit codes the kernel
       reports on the serial port, saves two screenshots and turns the machine off.
       It also types in the Russian and the Italian keyboard layout.
    3. In another machine it uses the desktop with the virtual mouse and keyboard: menu, dock, windows,
       panels, notifications, lock, and a gallery with popups and the clipboard.
    4. In a third one it changes the settings: colours, wallpaper, mouse, clock, and an export.
    5. In a fourth one it uses the applications: terminal, files, editor, pictures, task manager, calculator, disks, log.
    6. In a fifth one it sets up an empty disk image, creates two users and checks after a restart
       that passwords stay hidden and that nobody gets around the permissions.
    7. In a sixth one it uses the network against small servers in this script, records the sound card
       into a file and measures it, and works on two consoles.
    8. In a seventh one it goes back in time: undo, versions and the timeline of the desktop, and the
       history after the power failed while files were written.
    9. In an eighth one, with mouse and keyboard on USB, it uses the spreadsheet, paint, notes, calendar, alarms, the player and the games.
   10. In a ninth one, whose clock is years behind, it asks a time server, downloads a file that breaks off, refuses
       a wrong certificate, uses two network cards and IPv6, and opens pages in the browser. With the internet it
       also loads two real pages; without it, it says that this was skipped.
   11. In a tenth one, installed on a disk image, it lets programs of Windows in: curl with encrypted FTP, a browser with
       HTTPS and a Telnet client. It also tries wrong passwords and ends a connection from the desktop.
   12. In an eleventh one it reads the CD it was started from, and somebody plugs in a USB stick, works with it, ejects it,
       and pulls it out without a warning. A second CD has links to the files of the system, which must lead nowhere, and archives
       to unpack; an empty stick is formatted with FAT32 and with ext2.
   13. In a twelfth one, with two sound cards, it plays music from a stick, copies a large file at the same time and beeps over
       the music, and then listens to the recordings of both cards.
   14. In a thirteenth one a browser on Windows (ScreenClient.cs) shows the desktop: it logs in, opens an application, copies and
       pastes, and compares its picture with the real screen. Then the desktop ends it, and with "view only" it changes nothing.
   15. In a fourteenth one it runs scripts in Lua, also such that call themselves without end or never stop, installs packages from
       a file and from a template, and uses their windows. A package must not reach what its user has not allowed.
    The part Arm is not among them, because it needs the ISO for ARM64: cosmos build -p src/TheSailOS.Kernel -a arm64
    It starts that one on the "virt" machine of QEMU, types commands and opens the menu of the desktop.
    The first part runs alone, the others at the same time, each in its own process and machine.
    Build the ISO first: cosmos build -p src/TheSailOS.Kernel -a x64
.EXAMPLE
    tools/Test-Kernel.ps1 -Show
#>
[CmdletBinding()]
param(
    # Shows the QEMU windows.
    [switch] $Show,
    [ValidateSet('All', 'Boot', 'Shell', 'Desktop', 'Settings', 'Apps', 'Security', 'Services', 'History', 'Programs', 'Web', 'Remote', 'Screen', 'Media', 'Sound', 'Packages', 'Setup', 'Install', 'Arm')]
    [string] $Test = 'All',
    # whpx is much faster but needs the Windows Hypervisor Platform.
    [ValidateSet('tcg', 'whpx')]
    [string] $Accelerator = 'tcg',
    [int] $TimeoutSeconds = 90,
    # Runs only a long session on the desktop: windows open, move and close, the menu searches, the colours change.
    [int] $SoakMinutes = 0,
    # Five machines run at once, so not too much for each. Even less makes the garbage collector work.
    [int] $MemoryMB = 512
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$project = Join-Path $root 'src/TheSailOS.Kernel'
$architecture = if ($Test -eq 'Arm') { 'arm64' } else { 'x64' }
$iso = Join-Path $project "output-$architecture/TheSailOS.Kernel.iso"
$artifacts = Join-Path $root 'artifacts'
$qemuHome = Join-Path $env:LOCALAPPDATA 'Cosmos/Tools/qemu'
$readyPattern = '\[TheSailOS\] TheSailOS \S+ ready'
# The messages Cosmos itself prints, compared case-sensitively.
# The last one is about methods the collector cannot read completely; the crash comes later.
$faultPattern = 'slot table overflow|KERNEL PANIC|\*\*\* UNHANDLED EXCEPTION|CPU EXCEPTION: |System halted\.'

if (-not (Test-Path $iso)) { throw "No ISO at $iso. Run: cosmos build -p src/TheSailOS.Kernel -a $architecture" }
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

# While somebody writes a file, reading it now and then gives nothing.
function Read-Log([string] $Path) {
    for ($i = 0; $i -lt 50; $i++) {
        $log = [string](Get-Content $Path -Raw -ErrorAction SilentlyContinue)
        if ($log -match $readyPattern) { return $log }
        Start-Sleep -Milliseconds 200
    }
    throw "Cannot read $Path"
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
        $text = Read-Log $log
        $check = [regex]::Match($text, 'heap check: (\d+) unclean objects')
        if ($check.Groups[1].Value -ne '0') { throw "The repair of the collector does not work: '$($check.Value)'. See src/TheSailOS.Kernel.Plugs" }
        'PASS  the memory of dead objects is given out clean'
        if ([regex]::Match($text, 'heap check: (\d+) lost hash codes').Groups[1].Value -ne '0') { throw 'Objects in use lose their hash code or their lock. See src/TheSailOS.Kernel.Plugs' }
        'PASS  objects keep their hash code and their lock'
        if ($text -notmatch 'heap check: many references kept') { throw 'The collector loses references of a large method. See src/TheSailOS.Kernel.Plugs' }
        'PASS  the collector sees all references of a large method'
        if ($text -notmatch 'heap check: too much is refused in \d{1,3} ms') { throw 'Too much memory or too many calls do not end in an exception, or only after a long time. See src/TheSailOS.Kernel.Plugs' }
        'PASS  too much memory and too many calls end in an exception at once'
        if ($text -notmatch 'cipher check: 0 mistakes') { throw 'The processor or the emulator calculates wrongly: AES-GCM gives another result than on Windows.' }
        'PASS  the encryption gives what Windows calculates'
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
    $named = @{ ' ' = 'spc'; '.' = 'dot'; '/' = 'slash'; '-' = 'minus'; "'" = 'apostrophe'; "`n" = 'ret'; "`t" = 'tab'
        ';' = 'semicolon'; '=' = 'equal'; '[' = 'bracket_left'; ']' = 'bracket_right'; ',' = 'comma'; '\' = 'backslash' }
    $shifted = @{ '"' = 'apostrophe'; '_' = 'minus'; '~' = 'grave_accent'; '|' = 'backslash'; '&' = '7'; '>' = 'dot'; '<' = 'comma'
        '$' = '4'; '(' = '9'; ')' = '0'; '*' = '8'; '?' = 'slash'; '+' = 'equal'; '#' = '3'; '%' = '5'; '!' = '1'; '@' = '2'; '^' = '6'
        ':' = 'semicolon'; '{' = 'bracket_left'; '}' = 'bracket_right' }
    foreach ($char in $Text.ToCharArray()) {
        $key = [string] $char
        $codes = if ($shifted.ContainsKey($key)) { 'shift', $shifted[$key] }
            elseif ($key -cmatch '^[A-Z]$') { 'shift', $key.ToLowerInvariant() }
            elseif ($named.ContainsKey($key)) { , $named[$key] }
            elseif ($key -cmatch '^[a-z0-9]$') { , $key }
            else { throw "No key mapping for '$key'" }
        Send-Key $Qmp $codes
    }
}

# Presses keys together, for example 'ctrl', 'c'.
function Send-Key($Qmp, [string[]] $Codes) {
    $keys = @($Codes | ForEach-Object { @{ type = 'qcode'; data = $_ } })
    Invoke-Qmp $Qmp 'send-key' @{ keys = $keys; 'hold-time' = 20 }
    # QEMU works off the keys in the background, 40 ms for each; without the wait a mouse click would overtake them.
    Start-Sleep -Milliseconds (5 + 40 * $keys.Count)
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

# Starts the ISO in its own machine and waits until the kernel is ready and, without a disk, logged in.
# The first console shows the desktop, so text is typed on the second one unless another is asked for.
function Start-Machine([string] $Name, [string] $Disk, [string[]] $Devices = @(), [int] $Console = 2, [int] $BootEntry = 1, [string] $Firmware, [switch] $NoDisc, [string] $NewDisc) {
    $log = Join-Path $artifacts "$Name.log"
    Remove-Item $log -ErrorAction SilentlyContinue
    $listener = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, 0)
    $listener.Start(); $port = $listener.LocalEndpoint.Port; $listener.Stop()

    $display = if ($Show) { 'sdl' } else { 'none' }
    # QEMU reserves 1 GB for translated code by default; several machines at once would use up the page file.
    # The Windows hypervisor cannot run the newest instructions of "max" or emulate the interrupt controller for us.
    $accel, $cpu = if ($Accelerator -eq 'whpx') { 'whpx,kernel-irqchip=off', 'qemu64' } else { 'tcg,tb-size=256', 'max' }
    $drive = if ($Disk) { '-drive', "file=`"$Disk`",if=none,id=hd,format=raw", '-device', "ide-hd,drive=hd,bus=ide.1$(if ($NoDisc -or $NewDisc) { ',bootindex=1' })" } else { @() }
    $disc = @('-drive', "file=`"$iso`",if=none,id=cd,format=raw,readonly=on")
    # The machine for ARM64 is the one of "cosmos run -a arm64".
    $emulator, $board = if ($architecture -eq 'arm64') {
        'qemu-system-aarch64.exe', @('-M', 'virt,highmem=off', '-accel', 'tcg,tb-size=256', '-cpu', 'cortex-a72', '-bios', 'edk2-aarch64-code.fd', '-device', 'ramfb'
            '-device', 'virtio-scsi-pci,id=scsi0', '-device', 'scsi-cd,drive=cd,bus=scsi0.0,bootindex=0'
            '-device', 'virtio-keyboard-device', '-device', 'virtio-mouse-device')
    }
    else { 'qemu-system-x86_64.exe', @('-M', 'q35', '-accel', $accel, '-cpu', $cpu, '-device', 'ide-cd,drive=cd,bootindex=0') }
    if ($NoDisc) { $disc = @(); $board = $board[0..5] }
    # The computer starts from its disk and has another disc in the drive.
    if ($NewDisc) { $disc[1] = $disc[1].Replace($iso, $NewDisc); $board[-1] = 'ide-cd,drive=cd' }
    if ($Firmware) { $board += '-drive', "if=pflash,format=raw,readonly=on,file=`"$Firmware`"" }
    $process = Start-Process (Join-Path $qemuHome "bin/$emulator") -PassThru -NoNewWindow `
        -RedirectStandardError (Join-Path $artifacts "$Name.err") -ArgumentList (@(
        '-L', "`"$qemuHome/share/qemu`"", '-m', "${MemoryMB}M") + $disc + $board + @(
        '-no-reboot', '-display', $display, '-serial', "file:`"$log`"", '-qmp', "tcp:127.0.0.1:$port,server=on,wait=off") + $drive + $Devices)
    $machine = @{ Process = $process; Log = $log; Qmp = $null; X = 0; Y = 0; Console = $Console; Events = @{ 1 = 0; 2 = 0; 3 = 0 } }
    try {
        try { $machine.Qmp = Connect-Qmp $port }
        catch {
            # QEMU says itself what it does not like.
            throw "$($_.Exception.Message). $(Get-Content (Join-Path $artifacts "$Name.err") -Raw -ErrorAction SilentlyContinue)"
        }
        if ($BootEntry -gt 1) {
            # The menu of the boot loader waits 3 seconds, and any key stops its clock.
            $clock = [Diagnostics.Stopwatch]::StartNew()
            $menu = Join-Path $artifacts "$Name-menu.png"
            Start-Sleep -Milliseconds 2500
            for ($i = 1; $i -lt $BootEntry; $i++) { Send-Key $machine.Qmp 'down'; Start-Sleep -Milliseconds 200 }
            Save-Screenshot $machine.Qmp $menu
            Send-Key $machine.Qmp 'ret'
        }
        [void](Wait-SerialLog $log { param($text) $text -match $readyPattern } 'the ready line' $process)
        if ($Console -gt 1) {
            Show-Console $machine $Console
            if ((Get-Content $log -Raw) -match "$readyPattern, live") { [void](Wait-Event $machine 'the live session') }
        }
        $machine
    }
    catch {
        Stop-Machine $machine
        throw
    }
}

function Show-Console($Machine, [int] $Console) {
    $Machine.Console = $Console
    Send-Key $Machine.Qmp 'alt', "f$Console"
    Start-Sleep -Milliseconds 300
}

# Waits for a line of the kernel that was not there before the last call.
function Wait-Line($Machine, [string] $Pattern, [string] $What = $Pattern) {
    $start = [int] $Machine.Position
    # Keeps the place of the line: read a second time, the log might be shorter while QEMU is writing it.
    $found = @{}
    [void](Wait-SerialLog $Machine.Log {
            param($text)
            if ($text.Length -le $start) { return $false }
            $match = [regex]::Match($text.Substring($start), $Pattern)
            $found.End = $start + $match.Index + $match.Length
            $match.Success
        }.GetNewClosure() $What $Machine.Process)
    $Machine.Position = $found.End
}

function Stop-Machine($Machine) {
    if ($Machine.Qmp) { $Machine.Qmp.Client.Dispose() }
    if (-not $Machine.Process.HasExited) { $Machine.Process.Kill() }
}

# The kernel reports the end of each login and command on the serial port. Returns the exit code,
# or "started" or "failed" for a login.
function Wait-Event($Machine, [string] $What) {
    $console = $Machine.Console
    $pattern = "tty$console (?:command finished with exit code (\d+)|session (started)|login (failed))"
    $index = $Machine.Events[$console]++
    [void](Wait-SerialLog $Machine.Log { param($text) [regex]::Matches($text, $pattern).Count -gt $index }.GetNewClosure() $What $Machine.Process)
    $match = [regex]::Matches((Get-Content $Machine.Log -Raw), $pattern)[$index]
    ($match.Groups[1..3] | Where-Object Success).Value
}

# Types lines (a command and the answers to its questions) and compares the result.
function Invoke-Line($Machine, [string[]] $Lines, [string] $Expected, [string] $What = $Lines[0]) {
    Send-Text $Machine.Qmp (($Lines -join "`n") + "`n")
    $actual = Wait-Event $Machine "the result of '$What'"
    if ($actual -ne $Expected) {
        Save-Screenshot $Machine.Qmp (Join-Path $artifacts 'failed.png')
        throw "'$What' gave '$actual', expected '$Expected'. See artifacts/failed.png"
    }
    "PASS  $What -> $actual"
}

# Alt+Shift, held so shortly that no thread would notice: it proves that KeyboardManagerPlug works.
function Switch-Layout($Machine, [string] $Expected) {
    $count = [regex]::Matches((Get-Content $Machine.Log -Raw), "keyboard $Expected").Count
    $keys = @(@{ type = 'qcode'; data = 'alt' }, @{ type = 'qcode'; data = 'shift' })
    Invoke-Qmp $Machine.Qmp 'send-key' @{ keys = $keys; 'hold-time' = 5 }
    $pattern = "keyboard $Expected"
    [void](Wait-SerialLog $Machine.Log { param($text) [regex]::Matches($text, $pattern).Count -gt $count }.GetNewClosure() "the layout $Expected" $Machine.Process)
    Start-Sleep -Milliseconds 300
}

# Types a word in another layout and compares the checksum of what arrived.
function Invoke-Layout($Machine, [string] $Layout, [scriptblock] $Type, [string] $Checksum) {
    Send-Text $Machine.Qmp "ask word; echo `"`$word`" > word.txt; checksum word.txt | grep ^$Checksum`n"
    Start-Sleep -Milliseconds 300
    $order = 'en', 'ru', 'it'
    for ($i = 1; $order[$i - 1] -ne $Layout; $i++) { Switch-Layout $Machine $order[$i] }
    & $Type
    Start-Sleep -Milliseconds 200
    Save-Screenshot $Machine.Qmp (Join-Path $artifacts "keyboard-$Layout.png")
    for (; $i -le 3; $i++) { Switch-Layout $Machine $order[$i % 3] }
    Send-Text $Machine.Qmp "`n"
    $result = Wait-Event $Machine "typing in $Layout"
    if ($result -ne 0) { throw "Typing in the layout '$Layout' gave other letters. See artifacts/keyboard-$Layout.png" }
    "PASS  typing in the layout '$Layout'"
}

function Test-Arm {
    $machine = Start-Machine 'arm'
    $qmp = $machine.Qmp
    try {
        $text = Get-Content $machine.Log -Raw
        foreach ($line in '0 unclean objects', '0 lost hash codes', 'many references kept', 'too much is refused') {
            if ($text -notmatch "heap check: $line") { throw "The repair of the collector does not work on ARM64: '$line' is missing" }
        }
        'PASS  the repairs of the collector work on ARM64'
        Invoke-Line $machine 'whoami | grep thesail' 0 'the live user'
        Invoke-Line $machine 'write note.txt hello; cat note.txt | grep hello' 0
        Invoke-Line $machine 'test "$(seq 5 | grep -v 3 | wc -l)" = 4' 0
        Invoke-Line $machine 'memory; devices; date' 0
        Invoke-Line $machine 'date | grep 20[2-9][0-9]' 0 'the clock'
        Invoke-Line $machine 'service stop time; settime 2030-02-02 02:02; date | grep 2030' 0 'the clock can be set'
        Invoke-Line $machine 'netconfig dhcp' 0
        Invoke-Line $machine 'ping -n 2 10.0.2.2' 0 'the network'
        Save-Screenshot $qmp (Join-Path $artifacts 'arm-shell.png')

        Show-Console $machine 1
        Start-Sleep -Seconds 1
        # The driver for this keyboard does not know the key of the menu, so the mouse opens it.
        $machine.X, $machine.Y = 400, 300 # the pointer starts in the middle
        Send-Click $machine 204 542
        Wait-Line $machine 'desktop menu' 'the menu'
        Start-Sleep -Milliseconds 400
        Send-Text $qmp 'calc'
        Start-Sleep -Milliseconds 400
        Send-Text $qmp "`n"
        Wait-Line $machine 'desktop windows=1 active=calculator' 'the calculator'
        Wait-Line $machine 'desktop frames=' 'its picture'
        Save-Screenshot $qmp (Join-Path $artifacts 'arm-desktop.png')
        'PASS  the desktop opens its menu and an application'
    }
    finally { Stop-Machine $machine }
}

function Test-Shell {
    $steps = @(
        @{ Line = 'about'; Exit = 0 }
        @{ Line = 'help'; Exit = 0 }
        @{ Line = 'echo "two  spaces" end'; Exit = 0 }
        @{ Line = 'memory'; Exit = 0 }
        @{ Line = 'hlep'; Exit = 127 }
        @{ Line = 'echo )'; Exit = 2 }
        @{ Line = "if true`nthen false`nfi"; Exit = 1 }
        @{ Line = "ech`t -n x > tab.txt"; Exit = 0 }
        @{ Line = "test -f ta`t"; Exit = 0 }
        @{ Line = 'test "$(seq 5 | grep -v 3 | wc -l)" = 4'; Exit = 0 }
        @{ Line = "echo 'n=0; for i in `$(seq `$1); do n=`$((n + i)); done; exit `$n' > sum.sail; chmod +x sum.sail"; Exit = 0 }
        @{ Line = './sum.sail 10'; Exit = 55 }
        @{ Line = "echo 'run deep.sail' > deep.sail; run deep.sail"; Exit = 1 }
        @{ Line = "alias big='ls -1 | sort -r'; test `$(big | head -n 1) = tab.txt"; Exit = 0 }
        @{ Line = 'whoami'; Exit = 0 }
        @{ Line = 'write note.txt hello'; Exit = 0 }
        @{ Line = 'read note.txt'; Exit = 0 }
        @{ Line = 'disks'; Exit = 0 }
    )
    $bootScreenshot = Join-Path $artifacts 'boot.png'
    $shellScreenshot = Join-Path $artifacts 'shell.png'
    Remove-Item $bootScreenshot, $shellScreenshot -ErrorAction SilentlyContinue
    $machine = Start-Machine 'shell'
    $qmp = $machine.Qmp; $process = $machine.Process
    try {
        Start-Sleep -Milliseconds 300 # the prompt is drawn just after the session starts
        Save-Screenshot $qmp $bootScreenshot
        foreach ($step in $steps) { Invoke-Line $machine $step.Line $step.Exit }

        # The same keys in three languages. Alt+Shift switches, the right Alt key types the third character of a key.
        Invoke-Layout $machine 'ru' {
            Send-Text $qmp 'gfhec'; Send-Key $qmp 'alt_r', 'shift', 'backslash'; Send-Key $qmp 'shift', '3'
        } '16049063b19f0dbd'
        Invoke-Layout $machine 'it' {
            Send-Text $qmp 'perch'; Send-Key $qmp 'shift', 'bracket_left'; Send-Key $qmp 'spc'; Send-Key $qmp 'bracket_left'; Send-Text $qmp ' l'
            Send-Key $qmp 'equal'; Send-Key $qmp 'shift', 'minus'; Send-Key $qmp 'spc'; Send-Key $qmp 'alt_r', 'e'; Send-Key $qmp 'alt_r', 'semicolon'
        } '6d5d8dd71b39b379'
        Invoke-Line $machine 'keyboard' 0

        # Num Lock is about the number pad only; the arrows stay arrows.
        Send-Key $qmp 'num_lock'; Send-Key $qmp 'up'
        Invoke-Line $machine '' 0 'the last command back, with Num Lock on'
        Send-Text $qmp 'test 48/2 = '; Send-Key $qmp 'kp_4'; Send-Key $qmp 'kp_8'; Send-Key $qmp 'kp_divide'; Send-Key $qmp 'kp_2'
        Invoke-Line $machine '' 0 'the number pad types digits'
        Send-Key $qmp 'num_lock'
        Send-Key $qmp 'kp_8'
        Invoke-Line $machine '' 0 'without Num Lock the number pad has arrows'

        # A job that never waits must not slow down the keyboard, and Ctrl+C must end an endless loop.
        Invoke-Line $machine 'while true; do n=1; done &' 0
        $clock = [Diagnostics.Stopwatch]::StartNew()
        Invoke-Line $machine 'write note.txt while busy' 0
        '      typing and running took {0:F1} s next to a busy job' -f $clock.Elapsed.TotalSeconds
        Invoke-Line $machine 'kill 1; wait 1' 130
        Send-Text $qmp "while true; do n=1; done`n"
        Start-Sleep -Seconds 1
        # The right Alt key arrives as Ctrl and Alt together, but it only types.
        $ended = [regex]::Matches((Get-Content $machine.Log -Raw), 'command finished').Count
        Send-Key $qmp 'alt_r', 'c'
        Start-Sleep -Seconds 1
        if ([regex]::Matches((Get-Content $machine.Log -Raw), 'command finished').Count -ne $ended) { throw 'The right Alt key and C ended the loop' }
        Send-Key $qmp 'ctrl', 'c'
        $result = Wait-Event $machine 'Ctrl+C'
        if ($result -ne 130) { throw "Ctrl+C gave '$result', expected 130" }
        'PASS  Ctrl+C ends an endless loop'
        Send-Key $qmp 'up'; Send-Key $qmp 'up'; Send-Key $qmp 'up'
        Invoke-Line $machine '' 0 'the third command back, from the history'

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

function Send-Click($Machine, [int] $X, [int] $Y, [string] $Button = 'left', [int] $Milliseconds = 60) {
    Move-Pointer $Machine $X $Y
    foreach ($down in $true, $false) {
        Invoke-Qmp $Machine.Qmp 'input-send-event' @{ events = @(@{ type = 'btn'; data = @{ button = $Button; down = $down } }) }
        Start-Sleep -Milliseconds $Milliseconds
    }
}

# Presses the button at one place and lets it go at another.
function Send-Drag($Machine, [int] $FromX, [int] $FromY, [int] $ToX, [int] $ToY) {
    Move-Pointer $Machine $FromX $FromY
    Invoke-Qmp $Machine.Qmp 'input-send-event' @{ events = @(@{ type = 'btn'; data = @{ button = 'left'; down = $true } }) }
    Start-Sleep -Milliseconds 80
    Move-Pointer $Machine $ToX $ToY
    Invoke-Qmp $Machine.Qmp 'input-send-event' @{ events = @(@{ type = 'btn'; data = @{ button = 'left'; down = $false } }) }
    Start-Sleep -Milliseconds 80
}

# Opens the menu, searches and presses Enter.
function Open-FromMenu($Machine, [string] $Search) {
    Send-Key $Machine.Qmp 'meta_l'
    Wait-Line $Machine 'desktop menu' 'the menu'
    Start-Sleep -Milliseconds 400
    Send-Text $Machine.Qmp $Search
    # The keyboard of QEMU has room for about five keys. After a pause of the kernel the last one could get lost.
    Start-Sleep -Milliseconds 200
    Send-Key $Machine.Qmp 'ret'
}

# The page that shows what the renderer can do: popups, clipboard and layouts.
function Test-Gallery($Machine) {
    $qmp = $Machine.Qmp
    Open-FromMenu $Machine 'rend'
    Wait-Line $Machine 'active=gallery' 'the gallery'
    Send-Key $qmp 'alt', 'w'
    Wait-Line $Machine 'active=gallery placement=Maximized' 'the maximized gallery'
    Start-Sleep -Milliseconds 1500
    Save-Screenshot $qmp (Join-Path $artifacts 'gallery.png')

    Send-Click $Machine 899 446
    Start-Sleep -Milliseconds 700
    Save-Screenshot $qmp (Join-Path $artifacts 'gallery-list.png')
    Send-Key $qmp 'down'; Send-Key $qmp 'ret'
    Wait-Line $Machine 'gallery port=Venezia' 'the choice from the list'
    Start-Sleep -Milliseconds 500
    Send-Click $Machine 1005 446
    Start-Sleep -Milliseconds 700
    Send-Key $qmp 'ret'
    Wait-Line $Machine 'gallery choice=raise' 'the choice from the menu'
    Start-Sleep -Milliseconds 500
    Send-Click $Machine 1086 446 -Button right
    Start-Sleep -Milliseconds 700
    Send-Click $Machine 1116 470
    Wait-Line $Machine 'gallery choice=context' 'the choice from the context menu'
    'PASS  list, menu and context menu open and close'

    Send-Click $Machine 1005 486
    Switch-Layout $Machine 'ru'
    Send-Text $qmp 'gfhec'
    # Tab and not a click: on a busy computer QEMU delivers the mouse before keys that were pressed earlier.
    foreach ($keys in ('ctrl', 'a'), ('ctrl', 'c'), @('tab'), ('ctrl', 'v')) { Send-Key $qmp $keys }
    Start-Sleep -Milliseconds 500
    Save-Screenshot $qmp (Join-Path $artifacts 'gallery-typed.png')
    Wait-Line $Machine 'gallery pasted 5 letters, same=True' 'the text from the clipboard'
    Switch-Layout $Machine 'it'; Switch-Layout $Machine 'en'
    'PASS  Russian text goes through the clipboard'

    Send-Click $Machine 251 144
    Start-Sleep -Seconds 6
    Send-Click $Machine 251 144
    Send-Key $qmp 'alt', 'q'
    Wait-Line $Machine 'active=(?!gallery)' 'the closed gallery'
}

function Test-Desktop {
    $machine = Start-Machine 'desktop' -Console 1
    $qmp = $machine.Qmp
    try {
        Wait-Line $machine 'desktop session started' 'the live session'
        Wait-Line $machine 'desktop started in \d+ ms' 'the desktop'
        "PASS  the desktop starts by itself: $([regex]::Match((Get-Content $machine.Log -Raw), 'desktop started in \d+ ms').Value)"
        Start-Sleep -Seconds 2
        Save-Screenshot $qmp (Join-Path $artifacts 'desktop-start.png')

        # The kernel puts the pointer in the middle of the 1280x800 screen.
        $machine.X = 640; $machine.Y = 400
        Open-FromMenu $machine 'shor'
        Wait-Line $machine 'windows=1 active=shortcuts placement=Normal' 'the window from the menu'
        Open-FromMenu $machine 'about'
        Wait-Line $machine 'windows=2 active=about' 'the second window'
        Start-Sleep -Milliseconds 700
        Save-Screenshot $qmp (Join-Path $artifacts 'desktop-windows.png')
        'PASS  windows open from the menu'

        Send-Drag $machine 322 145 3 400
        Wait-Line $machine 'active=about placement=Left' 'the window at the left edge'
        Send-Drag $machine 322 92 600 200
        Wait-Line $machine 'active=about placement=Normal' 'the window pulled away from the edge'
        Send-Key $qmp 'alt', 'd'
        Wait-Line $machine 'placement=Right' 'the window on the right half'
        Send-Key $qmp 'alt', 'tab'
        Wait-Line $machine 'active=shortcuts' 'the other window after Alt+Tab'
        Send-Key $qmp 'alt', '2'
        Wait-Line $machine 'active=none placement= workspace=2' 'the second virtual desktop'
        Send-Key $qmp 'alt', '1'
        Wait-Line $machine 'active=shortcuts placement=Normal workspace=1' 'the first virtual desktop'
        Send-Click $machine 121 744
        Wait-Line $machine 'active=none placement= workspace=3' 'the third virtual desktop, with the mouse'
        Start-Sleep -Milliseconds 700
        Save-Screenshot $qmp (Join-Path $artifacts 'desktop-workspace.png')
        Send-Click $machine 45 744
        Wait-Line $machine 'active=shortcuts placement=Normal workspace=1' 'the first one again'
        'PASS  windows move, snap, switch and stay on their virtual desktop'

        # Ten clicks, faster than the windows are drawn: each one shows or hides the window. The button is down for only
        # 5 ms, which no thread would notice: it proves that MouseManagerPlug works.
        for ($i = 0; $i -lt 10; $i++) { Send-Click $machine 862 738 -Milliseconds 5; Start-Sleep -Milliseconds 60 }
        $start = $machine.Position
        [void](Wait-SerialLog $machine.Log { param($text) [regex]::Matches($text.Substring($start), 'desktop windows=2').Count -ge 10 }.GetNewClosure() 'ten quick clicks' $machine.Process)
        'PASS  no quick click is lost'

        # A click over a text console is not for the desktop, not even later.
        Start-Sleep -Seconds 1
        Send-Key $qmp 'alt', 'f2'
        Start-Sleep -Seconds 1
        $start = (Get-Content $machine.Log -Raw).Length
        Send-Click $machine 862 738
        Send-Key $qmp 'alt', 'f1'
        Start-Sleep -Seconds 2
        if ((Get-Content $machine.Log -Raw).Substring($start) -match 'desktop windows=') { throw 'A click over a text console reached the desktop' }
        'PASS  the desktop does not get the clicks over a text console'

        Send-Click $machine 1066 38
        Wait-Line $machine 'panel=language'
        Start-Sleep -Milliseconds 500
        Save-Screenshot $qmp (Join-Path $artifacts 'desktop-language.png')
        Send-Click $machine 1000 168
        Wait-Line $machine 'language=Russian'
        Start-Sleep -Milliseconds 800
        Save-Screenshot $qmp (Join-Path $artifacts 'desktop-russian.png')
        Send-Click $machine 1000 124
        Wait-Line $machine 'language=English'
        Send-Click $machine 1122 38
        Wait-Line $machine 'panel=appearance'
        Start-Sleep -Milliseconds 500
        Send-Click $machine 1166 148
        Wait-Line $machine 'theme=Day'
        Start-Sleep -Milliseconds 800
        Save-Screenshot $qmp (Join-Path $artifacts 'desktop-day.png')
        Send-Click $machine 1215 248
        Wait-Line $machine 'scale=125'
        Start-Sleep -Milliseconds 1000
        Save-Screenshot $qmp (Join-Path $artifacts 'desktop-125.png')
        Send-Click $machine 890 308
        Wait-Line $machine 'scale=100'
        Start-Sleep -Milliseconds 800
        Send-Click $machine 1015 148
        Wait-Line $machine 'theme=Night'
        'PASS  language, colours and scale change at once'

        # A text console next to the desktop, and a timer from there.
        Open-FromMenu $machine 'cons'
        $machine.Console = 2
        [void](Wait-Event $machine 'the session on the text console')
        Start-Sleep -Seconds 1 # the session is there since the click above, the console is shown only now
        Invoke-Line $machine 'timer 3s the tea is ready' 0
        Invoke-Line $machine 'desktop' 0 'the command that leads back to the desktop'
        Wait-Line $machine 'desktop notification'
        Start-Sleep -Milliseconds 900
        Save-Screenshot $qmp (Join-Path $artifacts 'desktop-notification.png')
        'PASS  a timer of the text console reports on the desktop'

        Send-Key $qmp 'alt', 'l'
        Wait-Line $machine 'desktop locked'
        Start-Sleep -Milliseconds 700
        Save-Screenshot $qmp (Join-Path $artifacts 'desktop-locked.png')
        Send-Key $qmp 'alt', 'q'
        Send-Key $qmp 'ret'
        Wait-Line $machine 'desktop unlocked'
        Send-Key $qmp 'alt', 'q'
        Wait-Line $machine 'windows=1' 'one window left after the lock'
        'PASS  the locked desktop ignores its shortcuts'

        Test-Gallery $machine
        if ((Get-Content $machine.Log -Raw) -match 'desktop error \w+') { throw "The desktop reported '$($Matches[0])'" }

        Open-FromMenu $machine 'shut'
        Wait-Line $machine 'desktop asks' 'the question before the shutdown'
        Start-Sleep -Milliseconds 500
        Send-Key $qmp 'ret'
        if (-not $machine.Process.WaitForExit($TimeoutSeconds * 1000)) { throw 'The desktop did not turn the machine off' }
        'PASS  the desktop turns the machine off'
        Select-String -Path $machine.Log -Pattern 'desktop frames=.*' | ForEach-Object { "      $($_.Matches[0].Value)" }
    }
    catch {
        # What was on the screen says more than the log.
        if (-not $machine.Process.HasExited) { Save-Screenshot $qmp (Join-Path $artifacts 'desktop-failed.png') }
        throw
    }
    finally {
        Stop-Machine $machine
    }
}

# Finds a page of the settings through the menu.
function Open-Settings($Machine, [string] $Search, [string] $Section) {
    Open-FromMenu $Machine $Search
    Wait-Line $Machine "settings section=$Section" "the settings page '$Section'"
    Start-Sleep -Milliseconds 700
}

function Test-Settings {
    $machine = Start-Machine 'settings' -Console 1
    $qmp = $machine.Qmp
    try {
        Wait-Line $machine 'desktop started in' 'the desktop'
        Start-Sleep -Seconds 2
        $machine.X = 640; $machine.Y = 400
        Send-Click $machine 862 738
        Wait-Line $machine 'active=settings placement=Normal' 'the settings from the dock'
        # Fills the screen, so that everything has its place.
        Send-Key $qmp 'alt', 'w'
        Wait-Line $machine 'active=settings placement=Maximized'

        Open-Settings $machine 'colours' 'appearance'
        foreach ($step in @(
                @{ X = 611; Y = 330; Line = 'accent=Teal'; Name = 'teal' }
                @{ X = 497; Y = 224; Line = 'theme=Contrast'; Name = 'contrast' }
                @{ X = 336; Y = 224; Line = 'theme=Night'; Name = 'night' }
                @{ X = 340; Y = 330; Line = 'accent=Sail'; Name = 'sail' })) {
            Send-Click $machine $step.X $step.Y
            Wait-Line $machine $step.Line
            Start-Sleep -Milliseconds 900
            Save-Screenshot $qmp (Join-Path $artifacts "settings-$($step.Name).png")
        }
        'PASS  themes and accents change at once'

        Open-Settings $machine 'wallp' 'wallpaper'
        Send-Click $machine 497 340
        Wait-Line $machine 'wallpaper=Waves'
        Start-Sleep -Milliseconds 900
        Save-Screenshot $qmp (Join-Path $artifacts 'settings-wallpaper.png')
        'PASS  the wallpaper changes'

        Open-Settings $machine 'mouse' 'mouse'
        Send-Click $machine 487 398
        Wait-Line $machine 'desktop language'
        Start-Sleep -Milliseconds 500
        Save-Screenshot $qmp (Join-Path $artifacts 'settings-pointer.png')
        Send-Click $machine 337 398
        Wait-Line $machine 'desktop language'
        'PASS  the size of the pointer changes'

        # Changing the clock needs an administrator, whom the live system asks only for a yes.
        Open-Settings $machine 'date and' 'clock'
        Send-Click $machine 1170 192
        Wait-Line $machine 'desktop asks' 'the question for an administrator'
        Start-Sleep -Milliseconds 500
        Send-Key $qmp 'ret'
        Start-Sleep -Milliseconds 700
        Send-Click $machine 1228 562
        Wait-Line $machine 'settings changed the system' 'another time zone'
        Send-Click $machine 1228 562
        Wait-Line $machine 'settings changed the system' 'one more time zone'
        Start-Sleep -Milliseconds 700
        Save-Screenshot $qmp (Join-Path $artifacts 'settings-clock.png')
        'PASS  an administrator changes the time zone'

        Open-Settings $machine 'startup' 'services'
        Start-Sleep -Milliseconds 700
        Save-Screenshot $qmp (Join-Path $artifacts 'settings-services.png')
        Open-Settings $machine 'users' 'users'
        Save-Screenshot $qmp (Join-Path $artifacts 'settings-users.png')
        Open-Settings $machine 'profiles' 'profiles'
        Send-Click $machine 340 482
        Start-Sleep -Milliseconds 900
        Save-Screenshot $qmp (Join-Path $artifacts 'settings-profiles.png')

        Show-Console $machine 2
        [void](Wait-Event $machine 'the session on the text console')
        Invoke-Line $machine 'test $(settings time.zone-minutes) = 120' 0 'the time zone on the console'
        Invoke-Line $machine 'grep wallpaper=waves Documents/settings.txt' 0 'the exported settings'
        Invoke-Line $machine 'grep system.time.zone-minutes=120 Documents/settings.txt' 0 'the exported settings of the system'
        Invoke-Line $machine 'settime 2031-02-03 04:05' 0
        Invoke-Line $machine 'test $(date) = 2031-02-03' 0
        Invoke-Line $machine 'grep accent=sail .desktop' 0 'the saved preferences'
        Invoke-Line $machine 'freespace' 0
        Show-Console $machine 1
        Start-Sleep -Seconds 1
        Save-Screenshot $qmp (Join-Path $artifacts 'settings-date.png')

        if ((Get-Content $machine.Log -Raw) -match 'desktop error \w+|settings change failed') { throw "The desktop reported '$($Matches[0])'" }
        Select-String -Path $machine.Log -Pattern 'desktop frames=.*' | Select-Object -Last 3 | ForEach-Object { "      $($_.Matches[0].Value)" }
    }
    catch {
        if (-not $machine.Process.HasExited) { Save-Screenshot $qmp (Join-Path $artifacts 'settings-failed.png') }
        throw
    }
    finally {
        Stop-Machine $machine
    }
}

# Types a command into the terminal on the desktop and compares its exit code.
function Invoke-Terminal($Machine, [string] $Line, [string] $Expected, [string] $What = $Line) {
    Send-Text $Machine.Qmp "$Line`n"
    Wait-Line $Machine "terminal command finished with exit code $Expected\r?\n" "the end of '$What'"
    "PASS  terminal: $What -> $Expected"
}

function Test-Apps {
    $machine = Start-Machine 'apps' -Console 1
    $qmp = $machine.Qmp
    try {
        Wait-Line $machine 'desktop started in' 'the desktop'
        Start-Sleep -Seconds 2
        $machine.X = 640; $machine.Y = 400

        Send-Click $machine 566 738
        Wait-Line $machine 'active=terminal' 'the terminal from the dock'
        Start-Sleep -Milliseconds 1200
        Invoke-Terminal $machine "echo 'for i in 1 2; do echo tide; done' > a.sail" 0 'write a script'
        Invoke-Terminal $machine 'test "$(run a.sail | wc -l)" = 2' 0
        Invoke-Terminal $machine 'seq 60' 0
        Send-Text $qmp "while true; do n=1; done`n"
        Start-Sleep -Milliseconds 800
        Send-Key $qmp 'ctrl', 'c'
        Wait-Line $machine 'terminal command finished with exit code 130' 'the end of the endless loop'
        'PASS  Ctrl+C ends an endless loop in a window'
        Send-Text $qmp 'read a.s'
        Send-Key $qmp 'tab'
        Invoke-Terminal $machine '' 0 'a completed name'
        Save-Screenshot $qmp (Join-Path $artifacts 'apps-terminal.png')

        # Another tab with a program that draws; the window closes with its last tab.
        Send-Key $qmp 'ctrl', 'shift', 't'
        Start-Sleep -Milliseconds 900
        Send-Text $qmp "textedit note.txt`n"
        Start-Sleep -Milliseconds 700
        Send-Text $qmp 'ahoy'
        Send-Key $qmp 'ctrl', 's'
        Start-Sleep -Milliseconds 400
        Save-Screenshot $qmp (Join-Path $artifacts 'apps-terminal-editor.png')
        Send-Key $qmp 'ctrl', 'q'
        Wait-Line $machine 'terminal command finished with exit code 0' 'the end of the editor'
        Send-Text $qmp "exit`n"
        Start-Sleep -Milliseconds 900
        Send-Text $qmp "exit`n"
        Wait-Line $machine 'windows=0' 'the closed terminal'
        'PASS  tabs and a full-screen program in the terminal'

        # A script from the list of files into the editor, only with keys: Documents, Downloads, a.sail.
        Send-Click $machine 492 738
        Wait-Line $machine 'active=files' 'the files from the dock'
        Start-Sleep -Milliseconds 1200
        1..3 | ForEach-Object { Send-Key $qmp 'down' }
        Save-Screenshot $qmp (Join-Path $artifacts 'apps-files.png')
        Send-Key $qmp 'ret'
        Wait-Line $machine 'active=editor' 'the editor with the script'
        Start-Sleep -Milliseconds 1200
        Send-Key $qmp 'ctrl', 'end'
        Send-Text $qmp "echo done # last`n"
        Send-Key $qmp 'ctrl', 's'
        Wait-Line $machine 'editor saved a file' 'the saved script'
        Start-Sleep -Milliseconds 500
        Save-Screenshot $qmp (Join-Path $artifacts 'apps-editor.png')
        Send-Key $qmp 'alt', 'q'
        Wait-Line $machine 'active=files' 'the files again'
        'PASS  the editor opens a script from the files and saves it'

        # note.txt is below a.sail. It goes into the trash.
        Start-Sleep -Milliseconds 500
        Send-Key $qmp 'down'
        Send-Key $qmp 'delete'
        Start-Sleep -Milliseconds 1200
        Send-Key $qmp 'alt', 'q'
        Wait-Line $machine 'windows=0'
        Send-Click $machine 566 738
        Wait-Line $machine 'active=terminal'
        Start-Sleep -Milliseconds 1200
        Invoke-Terminal $machine 'trash -l | grep note.txt' 0
        Invoke-Terminal $machine 'grep last a.sail; test ! -e note.txt' 0
        Invoke-Terminal $machine 'trash -r 1; grep ahoy note.txt' 0
        Send-Key $qmp 'alt', 'q'
        Wait-Line $machine 'windows=0'

        # A picture of the screen, shown and used as the wallpaper.
        Send-Key $qmp 'alt', 'p'
        Wait-Line $machine 'desktop screenshot' 'the picture of the screen'
        Send-Click $machine 492 738
        Wait-Line $machine 'active=files'
        Start-Sleep -Milliseconds 1200
        Send-Key $qmp 'down'; Send-Key $qmp 'ret' # Documents
        Start-Sleep -Milliseconds 1200
        Send-Key $qmp 'down'; Send-Key $qmp 'ret'
        Wait-Line $machine 'images shows a picture' 'the picture'
        # A picture leaves a lot of garbage, which is collected one second later with the interrupts off. The PS/2 mouse of
        # QEMU has room for 16 bytes, so a whole click in these 0.3 s could get lost.
        Start-Sleep -Milliseconds 2500
        Save-Screenshot $qmp (Join-Path $artifacts 'apps-images.png')
        Send-Click $machine 589 177
        Wait-Line $machine 'desktop shows the own wallpaper' 'the picture behind the windows'
        Send-Key $qmp 'alt', 'q'; Send-Key $qmp 'alt', 'q'
        Wait-Line $machine 'windows=0'
        Start-Sleep -Milliseconds 900
        Save-Screenshot $qmp (Join-Path $artifacts 'apps-wallpaper.png')
        'PASS  a screenshot is saved, shown and used as the wallpaper'

        Send-Click $machine 714 738
        Wait-Line $machine 'active=monitor' 'the task manager'
        Start-Sleep -Seconds 6
        Save-Screenshot $qmp (Join-Path $artifacts 'apps-monitor.png')
        Send-Key $qmp 'alt', 'q'
        Send-Click $machine 788 738
        Wait-Line $machine 'active=calculator' 'the calculator'
        Start-Sleep -Milliseconds 900
        Send-Text $qmp "2*(3+4)^2`n"
        Start-Sleep -Milliseconds 700
        Save-Screenshot $qmp (Join-Path $artifacts 'apps-calculator.png')
        Send-Key $qmp 'alt', 'q'
        Open-FromMenu $machine 'disks'
        Wait-Line $machine 'active=disks' 'the disks'
        Start-Sleep -Milliseconds 1500
        Save-Screenshot $qmp (Join-Path $artifacts 'apps-disks.png')
        Send-Key $qmp 'alt', 'q'
        Open-FromMenu $machine 'event log'
        Wait-Line $machine 'active=log' 'the event log'
        Start-Sleep -Milliseconds 1200
        Save-Screenshot $qmp (Join-Path $artifacts 'apps-log.png')
        'PASS  task manager, calculator, disks and event log open'

        if ((Get-Content $machine.Log -Raw) -match 'desktop error \w+|desktop \w+ failed: \w+|terminal error \w+') { throw "The desktop reported '$($Matches[0])'" }
        Select-String -Path $machine.Log -Pattern 'desktop frames=.*' | Select-Object -Last 2 | ForEach-Object { "      $($_.Matches[0].Value)" }
    }
    catch {
        if (-not $machine.Process.HasExited) { Save-Screenshot $qmp (Join-Path $artifacts 'apps-failed.png') }
        throw
    }
    finally {
        Stop-Machine $machine
    }
}

function Test-Security {
    # These passwords exist only on the disk image made here.
    $admin, $anna, $boris, $annaNew, $borisNew = 'harbour master 1', 'first for anna', 'first for boris', 'anna sails north', 'boris sails south'
    $mistake = 'typed by mistake'
    $disk = Join-Path $artifacts 'security.img'
    Remove-Item $disk -ErrorAction SilentlyContinue
    & (Join-Path $qemuHome 'bin/qemu-img.exe') create -q -f raw $disk 80M
    if ($LASTEXITCODE) { throw 'qemu-img could not create the disk image' }

    $machine = Start-Machine 'security-1-live' $disk
    try {
        Invoke-Line $machine 'setupdisk sata0', 'no' 1 'setupdisk without confirmation'
        Invoke-Line $machine 'setupdisk sata0', 'sata0' 0 'setupdisk sata0'
        Send-Text $machine.Qmp "reboot`n"
        if (-not $machine.Process.WaitForExit($TimeoutSeconds * 1000)) { throw 'reboot did not restart the machine' }
    }
    finally { Stop-Machine $machine }

    $machine = Start-Machine 'security-2-users' $disk
    try {
        if ((Get-Content $machine.Log -Raw) -notmatch "$readyPattern, new") { throw 'The new disk was not used' }
        Invoke-Line $machine 'admin', 'admin' failed 'first administrator with a weak password'
        Invoke-Line $machine 'captain', $admin, $admin started 'first administrator'
        Save-Screenshot $machine.Qmp (Join-Path $artifacts 'security-login.png')
        Invoke-Line $machine 'createuser annabella', $anna 0 'createuser annabella'
        Invoke-Line $machine 'createuser boris', $boris 0 'createuser boris'
        Invoke-Line $machine "createuser mallory $mistake" 2 'createuser with a password on the line'
        Invoke-Line $machine "alias ok='echo ok'" 0
        Invoke-Line $machine 'mkdir /shared' 0
        Invoke-Line $machine 'setpermissions /shared 777' 0
        Invoke-Line $machine 'write /shared/admin.txt mine' 0
        Invoke-Line $machine 'setpermissions /shared/admin.txt 644' 0
        Invoke-Line $machine 'logout' 0

        Invoke-Line $machine 'annabella', $anna, 'short' failed 'login without the required new password'
        Invoke-Line $machine 'annabella', $anna, $annaNew, $annaNew started 'login with a new password'
        Invoke-Line $machine 'write diary.txt private' 0
        Send-Text $machine.Qmp "reboot`n"
        if (-not $machine.Process.WaitForExit($TimeoutSeconds * 1000)) { throw 'reboot did not restart the machine' }
    }
    finally { Stop-Machine $machine }

    $machine = Start-Machine 'security-3-attack' $disk
    try {
        if ((Get-Content $machine.Log -Raw) -notmatch "$readyPattern, installed") { throw 'The accounts did not survive the restart' }
        Invoke-Line $machine 'boris', $boris, $borisNew, $borisNew started 'login after the restart'
        $attacks = @(
            'read /System/users.db', 'read ../../system/USERS.DB', 'copy /System/users.db stolen.txt'
            'ls /Home/annabella', 'read ../annabella/diary.txt', 'copy ../annabella mine', 'move ../annabella mine'
            'delete ../annabella/diary.txt', 'write ../annabella/diary.txt gone', 'write /shared/admin.txt gone'
            'setpermissions /shared/admin.txt 777', 'read /Home/ANNABE~1/diary.txt', 'ls /Home/ANNABE~1'
            'versions ../annabella/diary.txt', 'versions -p 1 ../annabella/diary.txt', 'restore -b 1 ../annabella/diary.txt'
            'restore -b 1 /Home/annabella', 'read /System/History/changes.log', 'restore -s -b 1'
            'cat < /System/users.db', 'echo x > ../annabella/x', 'echo x | tee -a /shared/admin.txt'
            'setupdisk sata0', 'useradmin grant boris', 'createuser mallory', 'settings login.max-failures 20')
        foreach ($attack in $attacks) { Invoke-Line $machine $attack 126 }
        Invoke-Line $machine 'write /shared/boris.txt mine' 0
        Invoke-Line $machine 'logout' 0
        Save-Screenshot $machine.Qmp (Join-Path $artifacts 'security-attack.png')

        for ($i = 1; $i -le 5; $i++) { Invoke-Line $machine 'annabella', "wrong $i" failed "wrong password $i" }
        Invoke-Line $machine 'annabella', $annaNew failed 'right password while locked'
        Invoke-Line $machine 'captain', $admin started 'another account is not locked'
        Invoke-Line $machine 'ok' 0 'an alias from before the restart'
        Send-Key $machine.Qmp 'up'; Send-Key $machine.Qmp 'up'
        Invoke-Line $machine '' 0 'a command from before the restart, from the history'
        Invoke-Line $machine 'setupdisk sata0' 1 'setupdisk on the running system'
        Invoke-Line $machine 'log 40' 0
        Save-Screenshot $machine.Qmp (Join-Path $artifacts 'security-log.png')

        # The login of the desktop on the same accounts.
        Show-Console $machine 1
        Wait-Line $machine 'desktop login'
        Start-Sleep -Milliseconds 500
        Send-Text $machine.Qmp "captain`twrong again`n"
        Start-Sleep -Seconds 3
        Save-Screenshot $machine.Qmp (Join-Path $artifacts 'security-desktop-login.png')
        if ((Get-Content $machine.Log -Raw) -match 'desktop session started') { throw 'The desktop accepted a wrong password' }
        Send-Text $machine.Qmp "$admin`n"
        Wait-Line $machine 'desktop session started'
        Start-Sleep -Seconds 1
        Send-Key $machine.Qmp 'alt', 'l'
        Wait-Line $machine 'desktop locked'
        Start-Sleep -Milliseconds 700
        Send-Text $machine.Qmp "$admin`n"
        Wait-Line $machine 'desktop unlocked'
        'PASS  the desktop logs in and unlocks with the password only'
        Show-Console $machine 2
        Invoke-Line $machine 'settings desktop.start 0' 0
        Send-Text $machine.Qmp "shutdown`n"
        if (-not $machine.Process.WaitForExit($TimeoutSeconds * 1000)) { throw 'shutdown did not turn the machine off' }
    }
    finally { Stop-Machine $machine }

    # Without the desktop the first console is a text console, and "desktop" starts it for the user of the shell.
    $machine = Start-Machine 'security-4-text' $disk -Console 1
    try {
        Start-Sleep -Milliseconds 500
        Invoke-Line $machine 'captain', $admin started 'login on the first console'
        Send-Text $machine.Qmp "desktop`n"
        Wait-Line $machine 'desktop session started'
        Wait-Line $machine 'desktop started in'
        Start-Sleep -Seconds 1
        Open-FromMenu $machine 'log'
        Wait-Line $machine 'desktop asks'
        Start-Sleep -Milliseconds 500
        Send-Key $machine.Qmp 'ret'
        $result = Wait-Event $machine 'the return to the shell'
        if ($result -ne 0) { throw "desktop gave '$result'" }
        Invoke-Line $machine 'whoami' 0 'the shell goes on after the desktop'
        Send-Text $machine.Qmp "shutdown`n"
        if (-not $machine.Process.WaitForExit($TimeoutSeconds * 1000)) { throw 'shutdown did not turn the machine off' }
    }
    finally { Stop-Machine $machine }

    foreach ($file in @($disk) + (Get-ChildItem $artifacts -Filter 'security-*.log').FullName) {
        $contents = [IO.File]::ReadAllText($file, [Text.Encoding]::Latin1)
        foreach ($password in $admin, $anna, $boris, $annaNew, $borisNew, $mistake) {
            if ($contents.Contains($password)) { throw "A password can be read in $file" }
        }
    }
    'PASS  no password on the disk or in the serial log'
}

function Test-History {
    $admin = 'Harbour-Lantern-7'
    $disk = Join-Path $artifacts 'history.img'
    Remove-Item $disk -ErrorAction SilentlyContinue
    & (Join-Path $qemuHome 'bin/qemu-img.exe') create -q -f raw $disk 80M
    if ($LASTEXITCODE) { throw 'qemu-img could not create the disk image' }

    # In memory, where the disk is small: old versions have to make room for new ones.
    $machine = Start-Machine 'history-1-live' $disk
    try {
        Invoke-Line $machine 'seq 60000 > big.txt; cp big.txt big2.txt; rm big2.txt' 0 'a large file'
        Invoke-Line $machine 'for i in $(seq 12); do echo $i >> big.txt; cp big.txt b$i.txt; rm b$i.txt; done' 0 'more versions than the disk has room for'
        Invoke-Line $machine 'undo; test "$(tail -n 1 b12.txt)" = 12' 0 'undo of the last delete'
        Invoke-Line $machine 'setupdisk sata0', 'sata0' 0 'setupdisk sata0'
        Send-Text $machine.Qmp "reboot`n"
        if (-not $machine.Process.WaitForExit($TimeoutSeconds * 1000)) { throw 'reboot did not restart the machine' }
    }
    finally { Stop-Machine $machine }

    $machine = Start-Machine 'history-2-disk' $disk
    try {
        Invoke-Line $machine 'captain', $admin, $admin started 'first administrator'
        Invoke-Line $machine 'mkdir log; seq 5 > log/a.txt; echo six >> log/a.txt; echo other > log/a.txt' 0 'three versions'
        Invoke-Line $machine 'test "$(versions log/a.txt | wc -l)" = 2' 0 'versions'
        Invoke-Line $machine 'versions -d 1 log/a.txt | grep -F "+ other"' 0 'versions -d'
        Invoke-Line $machine 'undo; grep six log/a.txt' 0 'undo'
        Invoke-Line $machine 'redo; grep other log/a.txt' 0 'redo'
        Invoke-Line $machine 'restore -n 4 log/a.txt; grep 5 log/a.txt && test -z "$(grep six log/a.txt)"' 0 'restore of a version'
        Invoke-Line $machine 'snapshot harbour; rm -f log; undo -l | grep "deleted /Home/captain/log"' 0 'a deleted directory in the list'
        Invoke-Line $machine 'undo; grep 5 log/a.txt' 0 'undo of a deleted directory'
        Invoke-Line $machine 'settings log.files 9; undo; test "$(settings log.files)" = 4' 0 'undo of a setting'
        Save-Screenshot $machine.Qmp (Join-Path $artifacts 'history-shell.png')

        # The power fails in the middle of the work.
        Send-Text $machine.Qmp 'while true; do n=$((n+1)); echo $n > w.txt; cp w.txt w$((n%9)).txt; rm w$((n%7)).txt; done'
        Send-Key $machine.Qmp 'ret'
        Start-Sleep -Milliseconds 4300
        $machine.Process.Kill()
        $machine.Process.WaitForExit()
    }
    finally { Stop-Machine $machine }

    $machine = Start-Machine 'history-3-after' $disk
    try {
        if ((Get-Content $machine.Log -Raw) -notmatch "$readyPattern, installed") { throw 'The volume did not survive the power failure' }
        Invoke-Line $machine 'captain', $admin started 'login after the power failure'
        Invoke-Line $machine 'grep 5 log/a.txt && test "$(versions log/a.txt | wc -l)" -gt 2' 0 'files and versions after the power failure'
        Invoke-Line $machine 'test -n "$(read w.txt)" && test "$(undo -l -n 500 | wc -l)" -gt 20' 0 'the history after the power failure'
        Invoke-Line $machine 'echo now > w.txt; undo; test "$(read w.txt)" != now' 0 'undo after the power failure'
        Invoke-Line $machine 'for word in $(snapshot -l | grep harbour); do restore -b $word log && break; done; echo end >> log/a.txt' 0 'restore to a snapshot'

        # The same history on the desktop: the timeline, a step back with the key, and the comparison.
        Show-Console $machine 1
        Wait-Line $machine 'desktop login'
        Start-Sleep -Milliseconds 500
        Send-Text $machine.Qmp "captain`t$admin`n"
        Wait-Line $machine 'desktop session started'
        Start-Sleep -Seconds 1
        $machine.X = 640; $machine.Y = 400
        Open-FromMenu $machine 'time machine'
        Wait-Line $machine 'timemachine mode=Files moments=\d\d' 'the timeline'
        Start-Sleep -Milliseconds 900
        Send-Key $machine.Qmp 'left'
        Start-Sleep -Milliseconds 900
        Save-Screenshot $machine.Qmp (Join-Path $artifacts 'history-timeline.png')
        Send-Key $machine.Qmp 'alt', 'q'
        Wait-Line $machine 'windows=0'
        Send-Click $machine 492 738
        Wait-Line $machine 'active=files' 'the files from the dock'
        Start-Sleep -Milliseconds 1200
        1..3 | ForEach-Object { Send-Key $machine.Qmp 'down' } # Documents, Downloads, log
        Send-Key $machine.Qmp 'delete'
        Start-Sleep -Milliseconds 1500
        Send-Key $machine.Qmp 'ctrl', 'z'
        Wait-Line $machine 'files went back in time' 'undo in the files'
        Start-Sleep -Milliseconds 900
        Save-Screenshot $machine.Qmp (Join-Path $artifacts 'history-files.png')
        Show-Console $machine 2
        Invoke-Line $machine 'grep end log/a.txt' 0 'Ctrl+Z brings back what was put into the trash'
        if ((Get-Content $machine.Log -Raw) -match 'desktop error \w+|desktop \w+ failed: \w+|timemachine failed') { throw "The desktop reported '$($Matches[0])'" }
        Send-Text $machine.Qmp "shutdown`n"
        if (-not $machine.Process.WaitForExit($TimeoutSeconds * 1000)) { throw 'shutdown did not turn the machine off' }
    }
    catch {
        if (-not $machine.Process.HasExited) { Save-Screenshot $machine.Qmp (Join-Path $artifacts 'history-failed.png') }
        throw
    }
    finally { Stop-Machine $machine }
}

# FTP sends files over these; they need the same numbers here and in the kernel.
$dataPorts = 50000..50009

function Get-FreePort {
    do {
        $listener = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, 0)
        $listener.Start(); $port = $listener.LocalEndpoint.Port; $listener.Stop()
    } while ($port -in $dataPorts)
    $port
}

# Windows may have given one of them to another program for a moment, and QEMU ends at once then.
function Wait-DataPorts {
    foreach ($port in $dataPorts) {
        for ($i = 0; ; $i++) {
            $listener = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, $port)
            try { $listener.Start(); break }
            catch { if ($i -ge 60) { throw "Port $port, which FTP needs, is taken by another program" }; Start-Sleep -Seconds 1 }
            finally { $listener.Stop() }
        }
    }
}

# The tones in a 16-bit stereo recording, which has no pauses: pieces of 20 ms with the same level and frequency belong together.
function Measure-Sound([string] $Path, [int] $MinimumPieces = 5) {
    $bytes = [IO.File]::ReadAllBytes($Path)
    $rate = [BitConverter]::ToInt32($bytes, 24)
    $size = [int] ($rate / 50)
    $tone = $null
    for ($start = 0; 47 + 4 * ($start + $size) -lt $bytes.Length; $start += $size) {
        $peak = 0; $crossings = 0; $previous = 0
        for ($i = $start; $i -lt $start + $size; $i++) {
            $sample = [BitConverter]::ToInt16($bytes, 44 + 4 * $i)
            if ($previous -lt 0 -and $sample -ge 0) { $crossings++ }
            if ($sample -gt $peak) { $peak = $sample }
            $previous = $sample
        }
        $isSame = $tone -and [Math]::Abs($peak - $tone.Peak) -lt 0.03 * $tone.Peak -and [Math]::Abs($crossings - $tone.Crossings / $tone.Pieces) -le 1.5
        if ($isSame) { $tone.Crossings += $crossings; $tone.Pieces++ }
        else {
            if ($tone.Pieces -gt $MinimumPieces) { $tone }
            $tone = @{ Peak = $peak; Crossings = $crossings; Pieces = 1 }
        }
    }
    if ($tone.Pieces -gt $MinimumPieces) { $tone }
}

function Test-Services {
    $sound = Join-Path $artifacts 'services.wav'
    Remove-Item $sound -ErrorAction SilentlyContinue
    $guestPort = Get-FreePort
    $server = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, 0); $server.Start()
    $udp = [Net.Sockets.UdpClient]::new([Net.IPEndPoint]::new([Net.IPAddress]::Loopback, 0))
    $tcpPort = $server.LocalEndpoint.Port; $udpPort = $udp.Client.LocalEndPoint.Port
    $machine = Start-Machine 'services' -Devices @(
        '-nic', "user,model=e1000e,hostfwd=tcp:127.0.0.1:${guestPort}-:2000"
        '-audiodev', "wav,id=snd,path=`"$sound`"", '-device', 'intel-hda', '-device', 'hda-duplex,audiodev=snd')
    try {
        Invoke-Line $machine 'netconfig dhcp' 0
        Invoke-Line $machine "netstatus | grep '^Gateway: .* 10.0.2.2`$'" 0
        Invoke-Line $machine "ping -n 2 10.0.2.2 | grep '^10.0.2.2 answered'" 0

        # The kernel as TCP client: the server here answers in capitals.
        Send-Text $machine.Qmp "test `$(tcpclient 10.0.2.2 $tcpPort hello from the sea | tr a-z A-Z) = AYE`n"
        $clock = [Diagnostics.Stopwatch]::StartNew()
        while (-not $server.Pending()) { if ($clock.Elapsed.TotalSeconds -gt 20) { throw 'The kernel did not connect' }; Start-Sleep -Milliseconds 50 }
        $client = $server.AcceptTcpClient(); $stream = $client.GetStream(); $stream.ReadTimeout = 20000
        $reader = [IO.StreamReader]::new($stream); $received = $reader.ReadLine()
        if ($received -ne 'hello from the sea') { throw "The TCP server received '$received'" }
        $stream.Write([Text.Encoding]::ASCII.GetBytes("aye`n"), 0, 4); $client.Close()
        $result = Wait-Event $machine 'the TCP answer'
        if ($result -ne 0) { throw "tcpclient gave '$result'" }
        'PASS  tcpclient talks to a server on Windows'

        Send-Text $machine.Qmp "udpclient 10.0.2.2 $udpPort ahoy`n"
        $from = [Net.IPEndPoint]::new([Net.IPAddress]::Any, 0); $udp.Client.ReceiveTimeout = 20000
        $message = [Text.Encoding]::UTF8.GetString($udp.Receive([ref] $from))
        [void] $udp.Send([Text.Encoding]::UTF8.GetBytes('aye'), 3, $from)
        $result = Wait-Event $machine 'the UDP answer'
        if ($message -ne 'ahoy' -or $result -ne 0) { throw "udpclient sent '$message' and gave '$result'" }
        'PASS  udpclient talks to a server on Windows'

        # The kernel as TCP server, in the background, for a client on Windows.
        Invoke-Line $machine 'tcpserver -n 1 2000 > heard &' 0
        $client = [Net.Sockets.TcpClient]::new('127.0.0.1', $guestPort); $stream = $client.GetStream(); $stream.ReadTimeout = 20000
        $stream.Write([Text.Encoding]::ASCII.GetBytes("from windows`n"), 0, 13)
        $echo = [IO.StreamReader]::new($stream).ReadLine(); $client.Close()
        if ($echo -ne 'from windows') { throw "tcpserver answered '$echo'" }
        Invoke-Line $machine 'wait' 0 'tcpserver answers a client on Windows'
        Invoke-Line $machine 'grep windows heard' 0

        Invoke-Line $machine 'volume 50; beep 1000 300; volume 100; beep 1000 300' 0

        Invoke-Line $machine 'ps' 0
        Invoke-Line $machine 'cpu' 0
        Invoke-Line $machine "schedule add 'every 10s' 'echo tick >> ticks'" 0
        Invoke-Line $machine 'timer 2s the tea is ready' 0
        Invoke-Line $machine "calc '2 * (3 + 4) ^ 2'" 0
        Invoke-Line $machine 'freespace' 0

        # Another console with a session of its own; the first one keeps its picture.
        Show-Console $machine 3
        [void](Wait-Event $machine 'the session on the third console')
        Invoke-Line $machine 'sleep 3; session' 0 'a session on the third console'
        Send-Text $machine.Qmp "textedit letter`n"
        Start-Sleep -Milliseconds 500
        Send-Text $machine.Qmp "Dear crew,`nahoy"
        Save-Screenshot $machine.Qmp (Join-Path $artifacts 'services-editor.png')
        Send-Key $machine.Qmp 'ctrl', 's'; Send-Key $machine.Qmp 'ctrl', 'q'
        if ((Wait-Event $machine 'the end of the editor') -ne 0) { throw 'textedit failed' }
        Invoke-Line $machine 'test "$(wc -l letter)" = "2 letter"' 0 'the editor saved the file'
        Send-Text $machine.Qmp "tetris`n"
        Start-Sleep -Milliseconds 700
        foreach ($key in 'left', 'up', 'spc', 'right', 'spc') { Send-Key $machine.Qmp $key }
        Save-Screenshot $machine.Qmp (Join-Path $artifacts 'services-tetris.png')
        Send-Key $machine.Qmp 'esc'
        if ((Wait-Event $machine 'the end of the game') -ne 0) { throw 'tetris failed' }
        'PASS  a game on the third console'
        Show-Console $machine 2
        Save-Screenshot $machine.Qmp (Join-Path $artifacts 'services.png')
        Invoke-Line $machine 'while test ! -f ticks; do sleep 1; done; grep tick ticks' 0 'the scheduled task has run'
        Invoke-Line $machine 'service stop scheduler; service stop network; netshutdown; netstatus' 1 'services stop and the network goes off'
        Send-Text $machine.Qmp "shutdown`n"
        if (-not $machine.Process.WaitForExit($TimeoutSeconds * 1000)) { throw 'shutdown did not turn the machine off' }
    }
    finally {
        Stop-Machine $machine
        $server.Stop(); $udp.Dispose()
    }

    # The virtual sound card makes everything quieter, so only the two levels are compared: 50 % is a quarter of the power curve.
    $tones = @(Measure-Sound $sound)
    if ($tones.Count -lt 3) { throw "Only $($tones.Count) tones were recorded" }
    $frequencies = $tones[0..2] | ForEach-Object { 50 * $_.Crossings / $_.Pieces }
    $ratio = $tones[0].Peak / $tones[1].Peak
    $text = '{0:F0}, {1:F0} and {2:F0} Hz, half volume has {3:P0} of the level' -f $frequencies[0], $frequencies[1], $frequencies[2], $ratio
    if ([Math]::Abs($frequencies[0] - 1000) -gt 20 -or [Math]::Abs($frequencies[1] - 1000) -gt 20 -or [Math]::Abs($frequencies[2] - 880) -gt 20 -or
        [Math]::Abs($ratio - 0.25) -gt 0.02) { throw "The recorded tones are wrong: $text" }
    "PASS  the sound card played two tones and the timer: $text"
}

# A web server, one with a certificate nobody knows, and a time server, all on this machine. They run until the job is stopped.
function Start-WebServers([byte[]] $File) {
    $shared = [hashtable]::Synchronized(@{ File = $File; Requests = [Collections.Concurrent.ConcurrentQueue[string]]::new(); Pages = @{} })
    $shared.Web = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, 0); $shared.Web.Start()
    $shared.Secure = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, 0); $shared.Secure.Start()
    $shared.Time = [Net.Sockets.UdpClient]::new([Net.IPEndPoint]::new([Net.IPAddress]::Loopback, 0))
    $key = [Security.Cryptography.RSA]::Create(2048)
    $request = [Security.Cryptography.X509Certificates.CertificateRequest]::new('CN=10.0.2.2', $key, 'SHA256', [Security.Cryptography.RSASignaturePadding]::Pkcs1)
    $names = [Security.Cryptography.X509Certificates.SubjectAlternativeNameBuilder]::new(); $names.AddIpAddress([Net.IPAddress]::Parse('10.0.2.2'))
    $request.CertificateExtensions.Add($names.Build())
    $made = $request.CreateSelfSigned([DateTimeOffset]::UtcNow.AddDays(-1), [DateTimeOffset]::UtcNow.AddDays(1))
    $shared.Certificate = [Security.Cryptography.X509Certificates.X509CertificateLoader]::LoadPkcs12($made.Export('Pfx'), $null)

    $serve = {
        param($shared, $listener, $isSecure)
        $ErrorActionPreference = 'Stop' # so that a closed listener ends the loop
        while ($true) {
            $client = $listener.AcceptTcpClient()
            try {
                $client.NoDelay = $true
                $stream = $client.GetStream(); $stream.ReadTimeout = 5000
                if ($isSecure) { $stream = [Net.Security.SslStream]::new($stream); $stream.AuthenticateAsServer($shared.Certificate) }
                $reader = [IO.StreamReader]::new($stream, [Text.Encoding]::ASCII)
                $lines = @(while ($line = $reader.ReadLine()) { $line })
                if (-not $lines) { continue }
                # A form stands behind an empty line.
                if (($lines -match '^Content-Length: (\d+)').Count) {
                    $sent = [char[]]::new([int] ([regex]::Match(($lines -match '^Content-Length: ')[0], '\d+').Value)); [void] $reader.ReadBlock($sent, 0, $sent.Length)
                    $lines += '', [string]::new($sent)
                }
                $shared.Requests.Enqueue($lines -join "`n")
                $path = $lines[0].Split(' ')[1]; $status = '200 OK'; $start = 0; $end = [int]::MaxValue; $extra = ''
                $type = 'application/octet-stream'
                if ($path -eq '/boat.bin') {
                    $body = $shared.File; $extra = "ETag: `"boat`"`r`n"
                    $range = $lines -match '^Range: bytes=(\d+)-'
                    # The first answer breaks off in the middle.
                    if ($range) { $start = [int] ([regex]::Match($range[0], '\d+').Value); $status = '206 Partial Content'; $extra += "Content-Range: bytes $start-$($body.Length - 1)/$($body.Length)`r`n" }
                    else { $end = [int] ($body.Length / 2) }
                }
                elseif ($shared.Pages.ContainsKey($path)) { $body = $shared.Pages[$path].Body; $type = $shared.Pages[$path].Type; $status = $shared.Pages[$path].Status ?? $status; $extra = $shared.Pages[$path].Extra }
                else { $body = [Text.Encoding]::ASCII.GetBytes('nothing'); $status = '404 Not Found' }
                $head = [Text.Encoding]::ASCII.GetBytes("HTTP/1.1 $status`r`nContent-Type: $type`r`nContent-Length: $($body.Length - $start)`r`nConnection: close`r`n$extra`r`n")
                $stream.Write($head, 0, $head.Length)
                $stream.Write($body, $start, [Math]::Min($body.Length, $end) - $start); $stream.Flush()
            }
            catch { }
            finally { $client.Close() }
        }
    }
    $tell = {
        param($shared)
        $ErrorActionPreference = 'Stop'
        $from = [Net.IPEndPoint]::new([Net.IPAddress]::Any, 0)
        while ($true) {
            $question = $shared.Time.Receive([ref] $from)
            $answer = [byte[]]::new(48); $answer[0] = 0x24; $answer[1] = 2
            [Array]::Copy($question, 40, $answer, 24, 8)
            $seconds = [uint32] ([DateTime]::UtcNow - [DateTime]::new(1900, 1, 1)).TotalSeconds
            $bytes = [BitConverter]::GetBytes($seconds); [Array]::Reverse($bytes)
            [Array]::Copy($bytes, 0, $answer, 32, 4); [Array]::Copy($bytes, 0, $answer, 40, 4)
            [void] $shared.Time.Send($answer, 48, $from)
        }
    }
    $shared.Jobs = @(
        1..3 | ForEach-Object { Start-ThreadJob -ThrottleLimit 8 $serve -ArgumentList $shared, $shared.Web, $false }
        Start-ThreadJob $serve -ArgumentList $shared, $shared.Secure, $true
        Start-ThreadJob $tell -ArgumentList $shared
    )
    $shared
}

function Stop-WebServers($Servers) {
    $Servers.Web.Stop(); $Servers.Secure.Stop(); $Servers.Time.Close()
    $Servers.Jobs | Remove-Job -Force
}

# A photo as cameras make them: JPEG, painted with a few shapes.
function New-Photo([int] $Width, [int] $Height) {
    $picture = [Drawing.Bitmap]::new($Width, $Height); $draw = [Drawing.Graphics]::FromImage($picture)
    $sky = [Drawing.Drawing2D.LinearGradientBrush]::new([Drawing.Rectangle]::new(0, 0, $Width, $Height), [Drawing.Color]::SkyBlue, [Drawing.Color]::MidnightBlue, 90)
    $draw.FillRectangle($sky, 0, 0, $Width, $Height); $draw.FillEllipse([Drawing.Brushes]::Gold, $Width * 0.7, $Height * 0.1, $Height * 0.2, $Height * 0.2)
    $draw.FillPolygon([Drawing.Brushes]::White, [Drawing.PointF[]] @([Drawing.PointF]::new($Width * 0.4, $Height * 0.2), [Drawing.PointF]::new($Width * 0.4, $Height * 0.7), [Drawing.PointF]::new($Width * 0.15, $Height * 0.7)))
    $stream = [IO.MemoryStream]::new(); $picture.Save($stream, [Drawing.Imaging.ImageFormat]::Jpeg); $draw.Dispose(); $picture.Dispose()
    , $stream.ToArray()
}

# Waits until the kernel has asked for something. Pages tell the server so what their scripts have seen.
function Wait-Request($Servers, [string] $Pattern, [string] $What, [int] $Seconds = 60) {
    $end = [DateTime]::UtcNow.AddSeconds($Seconds)
    while ([DateTime]::UtcNow -lt $end) {
        foreach ($request in $Servers.Requests) { if ($request -match $Pattern) { return $request } }
        Start-Sleep -Milliseconds 100
    }
    throw "The kernel did not ask for $What within $Seconds s"
}

# Scripts, forms and cookies, and pages that want to do harm.
function Test-LivingPages($Machine, $Servers, [string] $Web) {
    $qmp = $Machine.Qmp
    $order = @'
<!DOCTYPE html><html><head><title>Order</title><style>body { background: #F4F6FB } form { max-width: 560px; margin: 16px auto; background: white; border: 1px solid #D0D4E0; padding: 16px 24px } #send { background: #68217A; color: white }</style></head><body>
<form method=post action=/sent><h1>Order a boat</h1><p>Name <input name=name autofocus required placeholder="Your name"> <select name=kind><option value=s>Sloop<option value=k selected>Ketch</select></p>
<p><label><input type=checkbox name=crew checked> With a crew</label></p><ul id=list></ul><button id=send name=go value=1>Send</button></form><script>
const list = document.getElementById('list');
for (const boat of ['Sloop', 'Ketch', 'Yawl'].map(x => x.toUpperCase())) { const item = document.createElement('li'); item.textContent = boat; list.append(item) }
document.querySelector('input').addEventListener('input', e => { document.querySelector('h1').textContent = 'A boat for ' + e.target.value; if (e.target.value == 'anna') fetch('/note?typed-' + list.children.length + '-' + Math.round(list.getBoundingClientRect().height)) });
let n = 0; const timer = setInterval(() => { if (++n == 3) { clearInterval(timer); fetch('/note?timer').then(r => r.text()).then(t => fetch('/note?answer-' + t.trim())) } }, 50);
</script></body></html>
'@
    $utf8 = [Text.Encoding]::UTF8
    $pages = @{
        '/order.html' = $order
        '/sent' = "<title>Sent</title><h1>Thank you</h1><script>fetch('/note?cookies-' + encodeURIComponent(document.cookie))</script>"
        '/loop.html' = "<title>Loop</title><p>Still here<script>for (;;);</script>"
        '/deep.html' = "<title>Deep</title><p>Still here<script>let n = 0; function f() { n++; return f() + 1 } try { f() } catch (e) { fetch('/note?deep-' + e.name + '-' + n) }</script><script>$(('1+' * 4000))1</script><script>fetch('/note?after')</script>"
        '/greedy.html' = "<title>Greedy</title><p>Still here<script>const all = []; for (;;) all.push(new Array(100000).fill(all.length))</script>"
        '/after.html' = "<title>After</title><p>All is well<script>fetch('/note?room-' + new Array(200000).fill(1).length)</script>"
    }
    foreach ($path in $pages.Keys) { $Servers.Pages[$path] = @{ Type = 'text/html; charset=utf-8'; Body = $utf8.GetBytes($pages[$path]) } }
    $Servers.Pages['/sent'].Extra = "Set-Cookie: order=7; Max-Age=9999`r`nSet-Cookie: secret=1; HttpOnly`r`n"
    foreach ($note in 'timer', 'answer-hello', 'typed-3-\d+', 'cookies-order%3D7') { if ($note -notmatch '\\') { $Servers.Pages["/note?$note"] = @{ Type = 'text/plain'; Body = $utf8.GetBytes('hello') } } }

    $open = { param($path) Send-Key $qmp 'ctrl', 'l'; Start-Sleep -Milliseconds 400; Send-Text $qmp "$Web/$path`n"; Wait-Line $Machine 'browser shows a page' $path }
    $clock = [Diagnostics.Stopwatch]::StartNew()
    & $open 'order.html'
    $shown = $clock.Elapsed.TotalSeconds
    Wait-Line $Machine 'browser scripts have run' 'the scripts'
    '      {0:N1} s until the page, {1:N1} s until its scripts have run' -f $shown, $clock.Elapsed.TotalSeconds
    [void] (Wait-Request $Servers '^GET /note\?answer-hello' 'what a timer and fetch have found')
    'PASS  a script changes the page, waits and talks to its server'

    Send-Text $qmp 'anna'
    [void] (Wait-Request $Servers '^GET /note\?typed-3-[1-9]\d+ ' 'what the script knows about the page')
    Start-Sleep -Milliseconds 1500
    Save-Screenshot $qmp (Join-Path $artifacts 'web-form.png')
    Send-Key $qmp 'ret'
    $sent = Wait-Request $Servers '^POST /sent ' 'the form'
    if ($sent -notmatch "`nname=anna&kind=k&crew=on&go=1$") { throw "The form says '$(($sent -split "`n")[-1])'" }
    'PASS  a form is filled in and sent'
    # Its lines have to be read too, or each wait below would be answered by the page before.
    Wait-Line $Machine 'browser shows a page' 'the answer to the form'
    Wait-Line $Machine 'browser scripts have run' 'the script of the answer'
    $told = Wait-Request $Servers '^GET /note\?cookies-' 'the cookies'
    if ($told -notmatch '^GET /note\?cookies-order%3D7 ' -or $told -notmatch "`nCookie: order=7; secret=1") { throw 'A script sees a cookie it must not see, or the server does not get them' }
    'PASS  cookies are kept, and scripts do not see hidden ones'

    $clock.Restart()
    & $open 'deep.html'
    $deep = [regex]::Match((Wait-Request $Servers '^GET /note\?deep-RangeError' 'the end of a recursion'), '\d+').Value
    [void] (Wait-Request $Servers '^GET /note\?after' 'the script after it')
    '      {0:N1} s for a page that calls itself without end, it came {1} calls deep' -f $clock.Elapsed.TotalSeconds, $deep
    # Keys get lost while the greedy script works, because the collector stops everything. So its end has to be waited for.
    Wait-Line $Machine 'browser scripts have run' 'the end of that page'
    & $open 'greedy.html'
    Wait-Line $Machine 'browser scripts (were stopped|have run)' 'the end of the greedy script'
    & $open 'after.html'
    [void] (Wait-Request $Servers '^GET /note\?room-200000' 'a script on the page after the greedy one')
    '      {0:N1} s with one that takes all memory' -f $clock.Elapsed.TotalSeconds
    & $open 'loop.html'
    # The page loops for ever, but the desktop goes on.
    & $open 'harbours.html'
    'PASS  pages that want to do harm do none'
}

function Test-Browser($Machine, $Servers, [string] $Web, [bool] $IsOnline) {
    $qmp = $Machine.Qmp
    $words = 'The wind blows over the <i>wide sea</i>, and the boat goes on towards the <b>white cliffs</b>. ' * 14
    $page = "<!DOCTYPE html><html><head><title>Boats</title><link rel=stylesheet href=/boats.css></head><body><nav><a href=/>Home</a><a href=/harbours.html>Harbours</a></nav>" +
        "<main><h1>Boats of the north</h1><p>$words</p><img src=/photo.jpg width=420 alt='a photo'><table><tr><th>Boat<th>Length<tr><td>Sloop<td>9 m<tr><td>Ketch<td>14 m</table><p>$words</p></main></body></html>"
    $css = ':root{--sail:#68217A} body{margin:0;background:#FDFCFA} main{max-width:760px;margin:0 auto;padding:8px 24px} nav{display:flex;background:var(--sail);padding:12px 24px} nav a{color:white;text-decoration:none} h1{color:var(--sail)} td,th{border:1px solid #D8CCDD;padding:6px 10px}'
    $utf8 = [Text.Encoding]::UTF8
    $Servers.Pages['/boats.html'] = @{ Type = 'text/html; charset=utf-8'; Body = $utf8.GetBytes($page) }
    $Servers.Pages['/boats.css'] = @{ Type = 'text/css'; Body = $utf8.GetBytes($css) }
    $Servers.Pages['/harbours.html'] = @{ Type = 'text/html'; Body = $utf8.GetBytes('<title>Harbours</title><h1>Harbours</h1><p>Quiet water.') }
    $Servers.Pages['/photo.jpg'] = @{ Type = 'image/jpeg'; Body = New-Photo 1200 800 }

    Show-Console $Machine 1
    $Machine.X = 640; $Machine.Y = 400
    Start-Sleep -Milliseconds 700
    $Machine.Position = (Get-Content $Machine.Log -Raw).Length
    Open-FromMenu $Machine 'browser'
    Wait-Line $Machine 'active=browser' 'the browser'
    Start-Sleep -Milliseconds 1200
    # The whole screen, so that everything has its place.
    Send-Key $qmp 'alt', 'w'
    Wait-Line $Machine 'active=browser placement=Maximized'
    $clock = [Diagnostics.Stopwatch]::StartNew()
    Send-Text $qmp "$Web/boats.html`n"
    Wait-Line $Machine 'browser shows a page' 'the page'
    $shown = $clock.Elapsed.TotalSeconds
    Wait-Line $Machine 'browser pictures=1' 'the photo'
    '      {0:N1} s until the text, {1:N1} s with the photo of 1200 x 800' -f $shown, $clock.Elapsed.TotalSeconds
    Start-Sleep -Milliseconds 1200
    Save-Screenshot $qmp (Join-Path $artifacts 'web-page.png')
    'PASS  the browser shows a page with styles, a table and a photo'

    Send-Key $qmp 'pgdn'; Start-Sleep -Milliseconds 600; Send-Key $qmp 'pgdn'
    Start-Sleep -Milliseconds 900
    Save-Screenshot $qmp (Join-Path $artifacts 'web-scrolled.png')
    Send-Key $qmp 'home'
    Start-Sleep -Milliseconds 600
    # "Harbours" in the bar at the top of the page, then back with the key.
    Send-Click $Machine 118 210
    Wait-Line $Machine 'browser shows a page' 'the page behind the link'
    Start-Sleep -Milliseconds 700
    Send-Key $qmp 'backspace'
    Wait-Line $Machine 'browser shows a page' 'the page before'
    'PASS  a link leads to a page, and there is a way back'

    Test-LivingPages $Machine $Servers $Web

    if ($IsOnline) {
        Send-Key $qmp 'ctrl', 'l'
        Start-Sleep -Milliseconds 400
        $clock.Restart()
        Send-Text $qmp "https://en.wikipedia.org/wiki/Sail`n"
        Wait-Line $Machine 'browser shows a page' 'Wikipedia'
        '      {0:N1} s for a long article of Wikipedia' -f $clock.Elapsed.TotalSeconds
        Wait-Line $Machine 'browser scripts have run' 'the scripts of Wikipedia'
        '      {0:N1} s until its scripts have run' -f $clock.Elapsed.TotalSeconds
        Start-Sleep -Seconds 2
        Save-Screenshot $qmp (Join-Path $artifacts 'web-wikipedia.png')
        'PASS  the browser shows a page of Wikipedia'
    }

    # A file is no page: it becomes a download.
    Send-Key $qmp 'ctrl', 'l'
    Start-Sleep -Milliseconds 400
    Send-Text $qmp "$Web/boat.bin`n"
    Wait-Line $Machine 'active=downloads' 'the downloads'
    Wait-Line $Machine 'desktop notification' 'the end of the download'
    Start-Sleep -Milliseconds 3000
    Save-Screenshot $qmp (Join-Path $artifacts 'web-downloads.png')
    'PASS  a file from the browser becomes a download'
    Send-Key $qmp 'alt', 'q'
    Wait-Line $Machine 'active=browser'
    Send-Key $qmp 'alt', 'q'
    Wait-Line $Machine 'windows=0'
    $log = Get-Content $Machine.Log -Raw
    if ($log -match 'desktop error \w+') { throw "The desktop reported '$($Matches[0])'" }
}

# The clock of this machine is years behind, so secure pages prove that the time server has corrected it for the certificates too.
function Test-Web {
    $file = [byte[]]::new(3MB); [Random]::new(7).NextBytes($file)
    $sum = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($file)).ToLowerInvariant()
    $servers = Start-WebServers $file
    $web = "http://10.0.2.2:$($servers.Web.LocalEndpoint.Port)"
    $machine = Start-Machine 'web' -Devices @('-nic', 'user,model=e1000e', '-nic', 'user,model=e1000e,net=10.0.9.0/24,mac=52:54:00:12:34:99', '-rtc', 'base=2020-02-02T02:02:02')
    try {
        # Only the time server of this test may set the clock. With the internet the service has done it already.
        Invoke-Line $machine 'service stop time; settime 2020-02-02 02:02; date | grep 2020' 0 'the clock is years behind'
        Invoke-Line $machine 'netconfig dhcp' 0
        Invoke-Line $machine "download -o - https://example.com" 1 'a secure page with a wrong clock is refused'
        Invoke-Line $machine "settime -s 10.0.2.2:$($servers.Time.Client.LocalEndPoint.Port) && date | grep $([DateTime]::UtcNow.Year)" 0 'a time server corrects the clock'

        Invoke-Line $machine "download -c $sum $web/boat.bin && checksum boat.bin | grep ^$sum" 0 'a download that breaks off goes on and has the right checksum'
        if (-not ($servers.Requests | Where-Object { $_ -match 'Range: bytes=\d+-' })) { throw 'The kernel has asked for the whole file again' }
        Invoke-Line $machine "download $web/missing" 1
        Invoke-Line $machine "download https://10.0.2.2:$($servers.Secure.LocalEndpoint.Port)/" 1 'a certificate nobody knows is refused'
        if ($servers.Requests | Where-Object { $_ -match '^GET / ' }) { throw 'The kernel has talked to a server it cannot trust' }

        Invoke-Line $machine 'netstatus | grep "^IPv6: *fe80::"' 0
        Invoke-Line $machine 'ping -n 2 fec0::2 | grep "^fec0::2 answered"' 0
        Invoke-Line $machine 'netconfig card 2 && netstatus | grep "^Address: *10.0.9.15"' 0 'the second card gets its own address'
        Invoke-Line $machine 'netconfig card 1 && netstatus | grep "^Address: *10.0.2.15"' 0 'and the first one again'

        # The only thing here that needs the internet.
        $isOnline = try { [void] (Invoke-WebRequest 'https://example.com' -TimeoutSec 10); $true } catch { $false }
        if ($isOnline) {
            $clock = [Diagnostics.Stopwatch]::StartNew()
            Send-Text $machine.Qmp "download -o - https://example.com | grep `"Example Domain`"`n"
            if ((Wait-Event $machine 'a real secure page') -eq 0) { 'PASS  a real secure page, {0:N1} s' -f $clock.Elapsed.TotalSeconds }
            else {
                # The kernel tells the reason to the server of this test, as the name of a page.
                Send-Text $machine.Qmp "download -o - https://example.com > why.txt 2>&1; download `"$web/why-`$(head -n 1 why.txt | tr ' :/.' '____')`"`n"
                [void] (Wait-Event $machine 'the reason')
                $reason = @($servers.Requests | Where-Object { $_ -match '^GET /why-' })[-1] -split "`n" | Select-Object -First 1
                # What strangers on the internet do must not decide about a build.
                if (-not $env:CI) { throw "A real secure page failed: $reason" }
                "::warning::A real secure page failed: $reason"
                $isOnline = $false
            }
        }
        else { 'SKIP  a real secure page: this computer has no internet' }
        Save-Screenshot $machine.Qmp (Join-Path $artifacts 'web-console.png')
        Test-Browser $machine $servers $web $isOnline
    }
    catch {
        Save-Screenshot $machine.Qmp (Join-Path $artifacts 'web-failed.png')
        throw
    }
    finally {
        Stop-Machine $machine
        Stop-WebServers $servers
    }
}

# Scripts in Lua and packages, on the console and on the desktop.
function Test-Packages {
    $servers = Start-WebServers ([byte[]]::new(1))
    $web = "http://10.0.2.2:$($servers.Web.LocalEndpoint.Port)"
    $utf8 = [Text.Encoding]::UTF8
    # Each of these ends with an error in every Lua. Here they must not end the kernel, whose stacks have no guard.
    $check = @'
local bad = {
  calls = function() local function f() return 1 + f() end return f() end,
  index = function() local t = setmetatable({}, {}) getmetatable(t).__index = function(s, k) return s[k] end return t.x end,
  text = function() local t t = setmetatable({}, { __tostring = function() return tostring(t) end }) return tostring(t) end,
  sort = function() local function f(a, b) table.sort({ 3, 2, 1 }, f) return a < b end table.sort({ 3, 2, 1 }, f) end,
  gsub = function() local function f(s) return (s:gsub('.', f)) end return f('a') end,
  coroutines = function() local function f() coroutine.wrap(f)() end f() end,
  brackets = function() return assert(load('return ' .. ('('):rep(20000))) end,
  close = function() local function f() local x <close> = setmetatable({}, { __close = f }) end f() end,
  size = function() return ('x'):rep(1 << 40) end,
  json = function() local t = {} t.t = t return json.encode(t) end,
}
local names = {}
for name in pairs(bad) do names[#names + 1] = name end
table.sort(names)
for _, name in ipairs(names) do
  local start = os.clock()
  local ok, message = pcall(bad[name])
  print(name, not ok, #tostring(message) > 0, string.format('%.2f s', os.clock() - start))
  if ok then os.exit(3) end
end
local depth = 0
local function nest() depth = depth + 1 return pcall(nest) end
nest()
print('pcall in pcall', depth)
local count = 0
for word in ('the sea and the wind'):gmatch('%a+') do count = count + #word end
assert(count == 16 and ('%5.2f'):format(3.14159) == ' 3.14' and #'море' == 8)
local f <close> = assert(io.open('made.txt', 'w'))
f:write(json.encode({ 1, 'two', { three = 3.5 } }))
'@
    $spy = @'
local seen = {}
for _, path in ipairs { '~/note.txt', '/System/users.db', '~/.packages.list', '/Home' } do if io.open(path) or sail.list(path) then seen[#seen + 1] = path end end
for _, action in ipairs { function() sail.run('whoami') end, function() assert(sail.fetch('http://10.0.2.3/')) end, function() sail.notify('x') end } do if pcall(action) then seen[#seen + 1] = 'action' end end
print(#seen, sail.fetch('WEB/allowed').body)
'@
    # A package made elsewhere: a ZIP file as Windows writes it.
    $memory = [IO.MemoryStream]::new(); $zip = [IO.Compression.ZipArchive]::new($memory, 'Create', $true)
    foreach ($file in @{ 'package.txt' = "name = spy`nversion = 2.1`nallow = network 10.0.2.2`nallow = run whoami"; 'main.lua' = $spy.Replace('WEB', $web) }.GetEnumerator()) {
        $writer = [IO.StreamWriter]::new($zip.CreateEntry($file.Key).Open()); $writer.Write($file.Value); $writer.Dispose()
    }
    $zip.Dispose()
    $servers.Pages['/check.lua'] = @{ Type = 'text/plain'; Body = $utf8.GetBytes($check) }
    $servers.Pages['/spy.sailpkg'] = @{ Type = 'application/zip'; Body = $memory.ToArray() }
    $servers.Pages['/allowed'] = @{ Type = 'text/plain'; Body = $utf8.GetBytes('hello') }

    $machine = Start-Machine 'packages' -Devices @('-nic', 'user,model=e1000e')
    $qmp = $machine.Qmp
    try {
        Invoke-Line $machine "lua -e 'print(_VERSION, 7 // 2, sail.user)' | grep `"Lua 5.5.*3.*thesail`"" 0 'Lua calculates'
        Invoke-Line $machine 'netconfig dhcp' 0
        $clock = [Diagnostics.Stopwatch]::StartNew()
        Invoke-Line $machine "download $web/check.lua && lua check.lua" 0 'scripts that call themselves without end are only errors'
        '      {0:N1} s for all of them' -f $clock.Elapsed.TotalSeconds
        Save-Screenshot $qmp (Join-Path $artifacts 'packages-check.png')
        Invoke-Line $machine 'cat made.txt | grep "\[1,.two.,.*3.5"' 0 'a script writes a file'
        Send-Text $qmp "lua -e 'while true do pcall(function() while true do end end) end'`n"
        Start-Sleep -Seconds 2
        Send-Key $qmp 'ctrl', 'c'
        $result = Wait-Event $machine 'Ctrl+C in Lua'
        if ($result -ne 130) { throw "Ctrl+C gave '$result', expected 130" }
        'PASS  Ctrl+C ends a script that catches every error'

        Invoke-Line $machine 'write note.txt mine' 0
        Invoke-Line $machine "download $web/spy.sailpkg && package install -y spy.sailpkg" 0 'a package from the network'
        Invoke-Line $machine 'package deny spy 2; spy | grep "^0.*hello"' 0 'a package reaches only what it may'
        Invoke-Line $machine 'package deny spy 1; spy' 1 'and without the network it ends'
        Invoke-Line $machine 'package remove spy; spy' 127
        Invoke-Line $machine 'undo; package | grep "^spy .*2.1"' 0 'undo brings a package back'
        Invoke-Line $machine 'package new words && package install -y words && echo a b a | words | head -n 1 | grep "2  a"' 0 'a command from a template'
        Invoke-Line $machine 'package new -t app things && package install -y things' 0
        Invoke-Line $machine 'package new -t game bricks && package install -y bricks' 0

        Show-Console $machine 1
        $machine.X = 640; $machine.Y = 400
        Start-Sleep -Milliseconds 2500
        $machine.Position = (Get-Content $machine.Log -Raw).Length
        Open-FromMenu $machine 'things'
        Wait-Line $machine 'desktop package started' 'the application of a package'
        Start-Sleep -Milliseconds 1500
        Send-Text $qmp "Paint the boat`n"
        Start-Sleep -Milliseconds 800
        Send-Text $qmp "Buy a rope`n"
        Start-Sleep -Milliseconds 1200
        Save-Screenshot $qmp (Join-Path $artifacts 'packages-app.png')
        Send-Key $qmp 'alt', 'q'
        Wait-Line $machine 'windows=0'
        'PASS  the application of a package takes the keys'

        Open-FromMenu $machine 'bricks'
        Wait-Line $machine 'desktop package started' 'the game of a package'
        Start-Sleep -Milliseconds 1200
        $before = (Get-Content $machine.Log -Raw).Length
        Send-Key $qmp 'spc'
        Start-Sleep -Seconds 6
        Save-Screenshot $qmp (Join-Path $artifacts 'packages-game.png')
        $text = (Get-Content $machine.Log -Raw).Substring($before)
        $frames = [regex]::Matches($text, 'desktop frames=(\d+) average=([\d.]+) ms')
        if (-not $frames.Count -or [int] $frames[-1].Groups[1].Value -lt 5) { throw 'The game of a package does not move' } # On a busy computer it is slow.
        'PASS  the game of a package moves: {0} frames in 5 s, {1} ms for each' -f $frames[-1].Groups[1].Value, $frames[-1].Groups[2].Value
        Send-Key $qmp 'alt', 'q'
        Wait-Line $machine 'windows=0'
        if ((Get-Content $machine.Log -Raw) -match 'desktop error \w+|package ended with an error') { throw "The desktop reported '$($Matches[0])'" }

        # What the application has written is the list of its user.
        Show-Console $machine 2
        Invoke-Line $machine 'grep "Paint the boat.*Buy a rope" .packages/.data/things/list.json' 0 'its list is kept'
    }
    catch {
        Save-Screenshot $qmp (Join-Path $artifacts 'packages-failed.png')
        throw
    }
    finally {
        Stop-Machine $machine
        Stop-WebServers $servers
    }
}

# Talks to the Telnet server like a program for it: sends lines and waits for texts, without colours and movements.
function Connect-Telnet([int] $Port) {
    $client = [Net.Sockets.TcpClient]::new('127.0.0.1', $Port)
    @{ Client = $client; Stream = $client.GetStream(); Seen = ''; Place = 0 }
}

function Read-Telnet($Telnet, [string] $Text) {
    $buffer = [byte[]]::new(8192); $clock = [Diagnostics.Stopwatch]::StartNew()
    while ($true) {
        while ($Telnet.Client.Available -gt 0) {
            $count = $Telnet.Stream.Read($buffer, 0, $buffer.Length)
            $Telnet.Seen += [Text.Encoding]::UTF8.GetString($buffer, 0, $count) -replace "`e\[[0-9;?]*[A-Za-z]", ''
        }
        $place = $Telnet.Seen.IndexOf($Text, $Telnet.Place)
        if ($place -ge 0) { $Telnet.Place = $place + $Text.Length; return }
        if ($clock.Elapsed.TotalSeconds -gt 30) { throw "Telnet: '$Text' did not come, but '$($Telnet.Seen.Substring($Telnet.Place))'" }
        Start-Sleep -Milliseconds 20
    }
}

function Send-Telnet($Telnet, [string] $Line) {
    $bytes = [Text.Encoding]::UTF8.GetBytes("$Line`r`n"); $Telnet.Stream.Write($bytes, 0, $bytes.Length)
}

function Test-Screen {
    # This password exists only on the disk image made here.
    $admin = 'harbour master 1'
    $disk = Join-Path $artifacts 'screen.img'
    Remove-Item $disk -ErrorAction SilentlyContinue
    & (Join-Path $qemuHome 'bin/qemu-img.exe') create -q -f raw $disk 80M
    if ($LASTEXITCODE) { throw 'qemu-img could not create the disk image' }
    $machine = Start-Machine 'screen-1-live' $disk
    try {
        Invoke-Line $machine 'setupdisk sata0', 'sata0' 0 'setupdisk sata0'
        Send-Text $machine.Qmp "reboot`n"
        if (-not $machine.Process.WaitForExit($TimeoutSeconds * 1000)) { throw 'reboot did not restart the machine' }
    }
    finally { Stop-Machine $machine }

    $port = Get-FreePort
    $machine = Start-Machine 'screen-2' $disk -Devices @('-nic', "user,model=e1000e,hostfwd=tcp:127.0.0.1:${port}-:8443")
    $qmp = $machine.Qmp
    try {
        Invoke-Line $machine 'captain', $admin, $admin started 'first administrator'
        Invoke-Line $machine 'netconfig dhcp; remote on desktop; sleep 2; remote | grep "desktop *on"' 0 'an administrator turns it on'
        # The address of the certificate, as the system says it: the browser trusts only this one.
        $fingerprint = [Net.Security.SslStream]::new([Net.Sockets.TcpClient]::new('127.0.0.1', $port).GetStream(), $false, { $true })
        $fingerprint.AuthenticateAsClient('127.0.0.1'); $hash = $fingerprint.RemoteCertificate.GetCertHashString('SHA256'); $fingerprint.Dispose()
        Invoke-Line $machine "remote | tr -d : | grep $hash" 0 'the certificate is the one the system names'

        $sources = Join-Path $artifacts 'usings.cs'
        Set-Content $sources (('System', 'System.Collections.Generic', 'System.IO', 'System.Linq', 'System.Net.Http', 'System.Threading', 'System.Threading.Tasks' | ForEach-Object { "global using $_;" }) + '#nullable enable')
        Add-Type -Path $sources, (Join-Path $PSScriptRoot 'ScreenClient.cs'), (Join-Path $root 'tests/TheSailOS.Core.Tests/Network/Remote/Screen/ScreenDecoder.cs') -IgnoreWarnings -WarningAction SilentlyContinue
        if ([ScreenClient]::Open($port, 'captain', 'wrong', $hash)) { throw 'A wrong password lets a browser in' }
        Show-Console $machine 1
        $browser = [ScreenClient]::Open($port, 'captain', $admin, $hash)
        '      the first picture after {0:N0} ms, {1:N0} KB' -f $browser.Watch(20000, $true), ($browser.Bytes / 1KB)
        $browser.Type('captain'); $browser.Key('Tab'); $browser.Type($admin); $browser.Key('Enter')
        Wait-Line $machine 'desktop session started' 'the login from the browser'
        [void] $browser.Watch(3000)
        $browser.Key('MetaLeft'); $browser.Type('calc'); [void] $browser.Watch(1500); $browser.Key('Enter')
        Wait-Line $machine 'desktop windows=1 active=calculator' 'the calculator'
        [void] $browser.Watch(2500)
        $browser.Paste('6*7'); $browser.Key('KeyA', '', 2); $browser.Key('KeyC', '', 2)
        [void] $browser.Watch(2500)
        if ($browser.Copied -ne '6*7') { throw "The clipboard came back as '$($browser.Copied)'" }
        'PASS  a browser logs in, opens the calculator, and the clipboard goes there and back'

        # The same pixels as on the real screen, but for the mouse and the blinking line in the field.
        $picture = Join-Path $artifacts 'screen.ppm'
        for ($i = 0; $i -lt 5; $i++) {
            Invoke-Qmp $qmp 'screendump' @{ filename = $picture }
            [void] $browser.Watch(700)
            $different = $browser.CompareWith($picture)
            if ($different -lt 1200) { break }
        }
        Remove-Item $picture
        Save-Screenshot $qmp (Join-Path $artifacts 'screen-remote.png')
        if ($different -ge 1200) { throw "$different pixels in the browser are not as on the screen" }
        "PASS  the browser shows what the screen shows, but for $different pixels of the mouse"

        $times = foreach ($x in 566, 700, 566, 700, 566, 700) { [void] $browser.Watch(300); $browser.Mouse($x, 738); $browser.Watch(5000, $true) }
        '      {0:N0} ms from the mouse to the picture, {1:N1} frames/s while a window is dragged' -f ($times | Sort-Object)[3], $browser.Drag(560, 140, 5000)

        # The machine may show another console meanwhile.
        Show-Console $machine 2
        $frames = $browser.Frames
        $browser.Key('KeyQ', '', 4)
        Wait-Line $machine 'desktop windows=0' 'the end of the calculator'
        [void] $browser.Watch(1500)
        if ($browser.Frames -eq $frames) { throw 'The browser gets nothing while the machine shows a console' }
        Invoke-Line $machine 'remote | grep "captain *Desktop *10.0.2.2"' 0 'the browser works while the machine shows a console'

        # Seen at the machine, and ended there. The browser needs the password again.
        Show-Console $machine 1
        $machine.X = 640; $machine.Y = 400
        Start-Sleep -Seconds 1
        Send-Click $machine 898 38
        Wait-Line $machine 'desktop panel=remote' 'the panel with the connections'
        [void] $browser.Watch(1200)
        Save-Screenshot $qmp (Join-Path $artifacts 'screen-panel.png')
        Send-Click $machine 1176 172
        Wait-Line $machine 'desktop remote connection ended' 'the end of the connection'
        [void] $browser.Watch(5000)
        if ($browser.EndReason -ne 4) { throw "The browser was told $($browser.EndReason), expected 4" }
        $browser.Dispose()
        'PASS  the desktop shows the browser and ends it'

        Show-Console $machine 2
        Invoke-Line $machine 'settings remote.desktop-view-only 1' 0
        $browser = [ScreenClient]::Open($port, 'captain', $admin, $hash)
        [void] $browser.Watch(20000, $true)
        $browser.Key('MetaLeft'); $browser.Type('calc'); $browser.Key('Enter'); [void] $browser.Watch(3000)
        $log = Get-Content $machine.Log -Raw
        if (-not $browser.IsViewOnly -or $log.Substring($machine.Position) -match 'desktop menu') { throw 'A browser that may only look has opened the menu' }
        'PASS  with "view only" a browser changes nothing'
        Invoke-Line $machine 'remote off desktop; sleep 1; remote | grep "desktop *off"' 0 'and it is off again'
        [void] $browser.Watch(5000)
        if (-not $browser.EndReason) { throw 'The browser is still connected' }
        $browser.Dispose()
        Send-Text $qmp "shutdown`n"
        if (-not $machine.Process.WaitForExit($TimeoutSeconds * 1000)) { throw 'shutdown did not turn the machine off' }
    }
    catch {
        if (-not $machine.Process.HasExited) { Save-Screenshot $qmp (Join-Path $artifacts 'screen-failed.png') }
        throw
    }
    finally {
        Stop-Machine $machine
        Remove-Item $disk -ErrorAction SilentlyContinue
    }
    if (Select-String -Path (Join-Path $artifacts 'screen-2.log') -SimpleMatch $admin -Quiet) { throw 'A password reached the serial log' }
    'PASS  no password reached the serial log'
}

function Test-Remote {
    # This password exists only on the disk image made here.
    $admin = 'harbour master 1'
    $disk = Join-Path $artifacts 'remote.img'
    Remove-Item $disk -ErrorAction SilentlyContinue
    & (Join-Path $qemuHome 'bin/qemu-img.exe') create -q -f raw $disk 80M
    if ($LASTEXITCODE) { throw 'qemu-img could not create the disk image' }
    $machine = Start-Machine 'remote-1-live' $disk
    try {
        Invoke-Line $machine 'setupdisk sata0', 'sata0' 0 'setupdisk sata0'
        Send-Text $machine.Qmp "reboot`n"
        if (-not $machine.Process.WaitForExit($TimeoutSeconds * 1000)) { throw 'reboot did not restart the machine' }
    }
    finally { Stop-Machine $machine }

    # The ports for files must have the same numbers here, because the server tells them to the client.
    $web, $ftp, $telnet = (Get-FreePort), (Get-FreePort), (Get-FreePort)
    $forward = "hostfwd=tcp:127.0.0.1:${web}-:443,hostfwd=tcp:127.0.0.1:${ftp}-:21,hostfwd=tcp:127.0.0.1:${telnet}-:23"
    Wait-DataPorts
    $dataPorts | ForEach-Object { $forward += ",hostfwd=tcp:127.0.0.1:${_}-:$_" }
    $machine = Start-Machine 'remote-2' $disk -Devices @('-nic', "user,model=e1000e,$forward")
    $work = Join-Path $artifacts 'remote'; New-Item $work -ItemType Directory -Force | Out-Null
    try {
        Invoke-Line $machine 'captain', $admin, $admin started 'first administrator'
        Invoke-Line $machine 'netconfig dhcp' 0
        Invoke-Line $machine "remote | grep -c ' off`$' | grep 4" 0 'everything is off on a new system'
        $closed = [Net.Sockets.TcpClient]::new()
        # QEMU takes the connection itself, but nobody behind it says anything.
        [void] $closed.ConnectAsync('127.0.0.1', $telnet).Wait(1500); Start-Sleep -Seconds 2
        if ($closed.Connected -and $closed.Available) { throw 'Telnet answers although it is off' }
        $closed.Dispose()
        Invoke-Line $machine 'remote on web; remote on ftp; remote on telnet; sleep 2; remote' 0 'an administrator turns it on'
        Save-Screenshot $machine.Qmp (Join-Path $artifacts 'remote-console.png')

        # Encrypted FTP with the curl of Windows: there and back again, a list, and the time machine.
        $file = Join-Path $work 'boat.bin'; $back = Join-Path $work 'back.bin'
        $bytes = [byte[]]::new(2MB); [Random]::new(9).NextBytes($bytes); [IO.File]::WriteAllBytes($file, $bytes)
        $curl = @('-s', '-S', '-k', '--ssl-reqd', '--connect-timeout', '20', '--max-time', '90', '--user', "captain:$admin")
        $clock = [Diagnostics.Stopwatch]::StartNew()
        curl.exe @curl -T $file "ftp://127.0.0.1:$ftp/boat.bin"; if ($LASTEXITCODE) { throw "curl could not send the file: $LASTEXITCODE" }
        $sent = $clock.Elapsed.TotalSeconds; $clock.Restart()
        curl.exe @curl -o $back "ftp://127.0.0.1:$ftp/boat.bin"; if ($LASTEXITCODE) { throw "curl could not get the file: $LASTEXITCODE" }
        '      2 MiB encrypted: {0:N1} s there, {1:N1} s back' -f $sent, $clock.Elapsed.TotalSeconds
        if ((Get-FileHash $file).Hash -ne (Get-FileHash $back).Hash) { throw 'The file has changed on its way' }
        Invoke-Line $machine "checksum boat.bin | grep -i ^$((Get-FileHash $file).Hash)" 0 'a file goes there and back with FTPS'
        [IO.File]::WriteAllText($file, 'short'); curl.exe @curl -T $file "ftp://127.0.0.1:$ftp/boat.bin"; if ($LASTEXITCODE) { throw "curl could not replace the file: $LASTEXITCODE" }
        Invoke-Line $machine "grep short boat.bin && undo && checksum boat.bin | grep -i ^$((Get-FileHash $back).Hash)" 0 'undo brings back what FTP has replaced'
        # A small file comes together with the end of the handshake and the goodbye.
        1..10 | ForEach-Object { curl.exe @curl -T $file "ftp://127.0.0.1:$ftp/tiny$_"; if ($LASTEXITCODE) { throw "curl could not send the small file ${_}: $LASTEXITCODE" } }
        Invoke-Line $machine 'cat tiny* | wc -c | grep 50' 0 'ten small files arrive'
        $list = curl.exe @curl "ftp://127.0.0.1:$ftp/"; if ("$list" -notmatch 'captain .* 2097152 .* boat\.bin') { throw "The list is '$list'" }
        curl.exe -s --connect-timeout 20 --max-time 30 --user "captain:$admin" "ftp://127.0.0.1:$ftp/" | Out-Null
        if ($LASTEXITCODE -ne 67) { throw "FTP without encryption gave $LASTEXITCODE, expected 67 (login denied)" }
        'PASS  FTP lists files, and refuses a login without encryption'

        # The status page, as a browser gets it.
        $clock.Restart()
        $page = Invoke-WebRequest "https://127.0.0.1:$web/" -SkipCertificateCheck -SessionVariable browser -TimeoutSec 60
        if ($page.Content -notmatch 'name="password"' -or $page.Content -match 'scheduler') { throw 'The page says something before the login' }
        $page = Invoke-WebRequest "https://127.0.0.1:$web/login" -SkipCertificateCheck -WebSession $browser -Method Post -Body @{ name = 'captain'; password = $admin } -Headers @{ 'Accept-Language' = 'it' } -TimeoutSec 60
        if ($page.Content -notmatch '<h2>Servizi</h2>' -or $page.Content -notmatch 'scheduler') { throw 'The status page does not show the services' }
        [IO.File]::WriteAllText((Join-Path $work 'status.html'), $page.Content)
        '      {0:N1} s for the login and the page' -f $clock.Elapsed.TotalSeconds
        'PASS  the status page opens after a login only'
        Invoke-Line $machine 'remote | grep "captain *Web *10.0.2.2"' 0 'the system knows who is in'
        # Curl was logged in fourteen times before.
        Invoke-Line $machine 'remote end 15' 0 'an administrator ends the connection'
        $status = (Invoke-WebRequest "https://127.0.0.1:$web/status" -SkipCertificateCheck -WebSession $browser -SkipHttpErrorCheck -TimeoutSec 60).StatusCode
        if ($status -ne 401) { throw "The page still answers with $status" }
        $clock.Restart()
        1..40 | ForEach-Object { curl.exe -s -k --max-time 20 -o NUL "https://127.0.0.1:$web/"; if ($LASTEXITCODE) { throw "Connection $_ failed: $LASTEXITCODE" } }
        '      40 connections in {0:N1} s' -f $clock.Elapsed.TotalSeconds
        # The connection of Invoke-WebRequest stays open for 15 seconds.
        Invoke-Line $machine 'sleep 16; ps | grep -c " web " | grep "^1$"' 0 'forty connections leave no process behind'

        # The shell of another machine.
        $shell = Connect-Telnet $telnet
        Read-Telnet $shell 'User:'; Send-Telnet $shell 'captain'; Read-Telnet $shell 'Password:'; Send-Telnet $shell $admin; Read-Telnet $shell '~>'
        if ($shell.Seen.Contains($admin)) { throw 'The password was sent back' }
        Send-Telnet $shell 'echo from windows > heard; seq 3 | tr "\n" "+"'; Read-Telnet $shell '1+2+3+'
        Send-Telnet $shell 'echo $((40 + 2)) $(whoami)'; Read-Telnet $shell '42captain'
        Invoke-Line $machine 'grep windows heard' 0 'a Telnet client works in the shell'

        # Seen on the desktop, and ended there.
        Show-Console $machine 1
        Start-Sleep -Milliseconds 500
        Send-Text $machine.Qmp "captain`t$admin`n"
        Wait-Line $machine 'desktop started in' 'the desktop'
        Start-Sleep -Milliseconds 2500
        $machine.X = 640; $machine.Y = 400
        Send-Click $machine 898 38
        Wait-Line $machine 'desktop panel=remote' 'the panel with the connections'
        Start-Sleep -Milliseconds 900
        Save-Screenshot $machine.Qmp (Join-Path $artifacts 'remote-panel.png')
        Send-Click $machine 1176 172
        Wait-Line $machine 'desktop remote connection ended' 'the end of the connection'
        $clock.Restart()
        while (-not ($shell.Client.Client.Poll(0, 'SelectRead') -and $shell.Client.Available -eq 0)) {
            if ($shell.Client.Available) { [void] $shell.Stream.Read([byte[]]::new(8192), 0, 8192) }
            if ($clock.Elapsed.TotalSeconds -gt 20) { throw 'The Telnet client is still connected' }
            Start-Sleep -Milliseconds 50
        }
        $shell.Client.Dispose()
        'PASS  the desktop shows the connection and ends it'

        # Three wrong passwords keep the address out, but not the user at the machine.
        $guess = Connect-Telnet $telnet
        1..3 | ForEach-Object { Read-Telnet $guess 'User:'; Send-Telnet $guess 'captain'; Read-Telnet $guess 'Password:'; Send-Telnet $guess "guess $_"; Read-Telnet $guess 'refused' }
        $guess.Client.Dispose()
        curl.exe @curl "ftp://127.0.0.1:$ftp/" 2>$null | Out-Null
        if (-not $LASTEXITCODE) { throw 'The right password still works from the blocked address' }
        Show-Console $machine 2
        Invoke-Line $machine 'log 40 | grep "is blocked for 5 min"' 0 'three wrong passwords block the address, not the account'
        Invoke-Line $machine 'remote off web; remote off ftp; remote off telnet; remote | grep -c " off$" | grep 4' 0 'and everything is off again'
        Send-Text $machine.Qmp "shutdown`n"
        if (-not $machine.Process.WaitForExit($TimeoutSeconds * 1000)) { throw 'shutdown did not turn the machine off' }
    }
    catch {
        if (-not $machine.Process.HasExited) {
            # The event log of the system knows why a transfer was cut off.
            Send-Text $machine.Qmp "log 12`n"
            Start-Sleep -Seconds 3
        }
        if (-not $machine.Process.HasExited) { Save-Screenshot $machine.Qmp (Join-Path $artifacts 'remote-failed.png') }
        Select-String $machine.Log -Pattern 'Warning: |Error: |cipher check' | ForEach-Object { "      $($_.Line)" } | Out-Host
        throw
    }
    finally {
        Stop-Machine $machine
        Remove-Item $disk -ErrorAction SilentlyContinue
    }
    if (Select-String -Path (Join-Path $artifacts 'remote-2.log') -SimpleMatch $admin -Quiet) { throw 'A password reached the serial log' }
    'PASS  no password reached the serial log'
}

# A stick as one buys it: one FAT32 partition of 300 MB with clusters of 4 KiB. It gets a label, one small file and a song.
function New-StickImage([string] $Path, [string] $Label, [string] $Text, [byte[]] $Song = @()) {
    $sectors, $reserved, $tableSectors, $first = 600000, 32, 600, 2048
    # Only the beginning is written, the rest of the file stays empty.
    $image = [byte[]]::new(2MB + $Song.Length)
    $boot = [byte[]]::new(512)
    [byte[]] (0xEB, 0x58, 0x90) + [Text.Encoding]::ASCII.GetBytes('MSWIN4.1') | ForEach-Object { $i = 0 } { $boot[$i++] = $_ }
    $numbers = @(, @(11, 512, 2)) + @(, @(13, 8, 1)) + @(, @(14, $reserved, 2)) + @(, @(16, 2, 1)) + @(, @(21, 0xF8, 1)) + @(, @(24, 63, 2)) +
        @(, @(26, 255, 2)) + @(, @(28, $first, 4)) + @(, @(32, $sectors, 4)) + @(, @(36, $tableSectors, 4)) + @(, @(44, 2, 4)) + @(, @(48, 1, 2)) + @(, @(50, 6, 2)) +
        @(, @(64, 0x80, 1)) + @(, @(66, 0x29, 1)) + @(, @(67, 0x12345678, 4)) + @(, @(510, 0xAA55, 2))
    foreach ($number in $numbers) { [Array]::Copy([BitConverter]::GetBytes([uint32] $number[1]), 0, $boot, $number[0], $number[2]) }
    [Text.Encoding]::ASCII.GetBytes('NO NAME    FAT32   ').CopyTo($boot, 71)
    $boot.CopyTo($image, 0); $boot.CopyTo($image, 6 * 512)
    foreach ($at in 1, 7) {
        [BitConverter]::GetBytes([uint32] 0x41615252).CopyTo($image, $at * 512); [BitConverter]::GetBytes([uint32] 0x61417272).CopyTo($image, $at * 512 + 484)
        [BitConverter]::GetBytes([uint32]::MaxValue).CopyTo($image, $at * 512 + 488); [BitConverter]::GetBytes([uint32]::MaxValue).CopyTo($image, $at * 512 + 492)
        $image[$at * 512 + 510] = 0x55; $image[$at * 512 + 511] = 0xAA
    }

    # The first two entries are fixed, then the root directory and the file, one cluster each.
    foreach ($copy in 0, 1) {
        $table = ($reserved + $copy * $tableSectors) * 512
        [BitConverter]::GetBytes([uint32] 0x0FFFFFF8).CopyTo($image, $table)
        1..3 | ForEach-Object { [BitConverter]::GetBytes([uint32] 0x0FFFFFFF).CopyTo($image, $table + 4 * $_) }
        # The song lies in one piece from cluster 4 on.
        $clusters = [int] [Math]::Ceiling($Song.Length / 4096)
        for ($i = 0; $i -lt $clusters; $i++) {
            [BitConverter]::GetBytes([uint32] $(if ($i -eq $clusters - 1) { 0x0FFFFFFF } else { $i + 5 })).CopyTo($image, $table + 4 * ($i + 4))
        }
    }

    $root = ($reserved + 2 * $tableSectors) * 512
    [Text.Encoding]::ASCII.GetBytes($Label.PadRight(11)).CopyTo($image, $root); $image[$root + 11] = 8
    [Text.Encoding]::ASCII.GetBytes('HELLO   TXT').CopyTo($image, $root + 32); $image[$root + 32 + 11] = 0x20
    $image[$root + 32 + 26] = 3; [BitConverter]::GetBytes([uint32] $Text.Length).CopyTo($image, $root + 32 + 28)
    [Text.Encoding]::ASCII.GetBytes($Text).CopyTo($image, $root + 4096)
    if ($Song.Length) {
        [Text.Encoding]::ASCII.GetBytes('SONG    WAV').CopyTo($image, $root + 64); $image[$root + 64 + 11] = 0x20
        $image[$root + 64 + 26] = 4; [BitConverter]::GetBytes([uint32] $Song.Length).CopyTo($image, $root + 64 + 28)
        $Song.CopyTo($image, $root + 2 * 4096)
    }

    $mbr = [byte[]]::new(512)
    $mbr[446] = 0x80; $mbr[450] = 0x0C; $mbr[510] = 0x55; $mbr[511] = 0xAA
    [BitConverter]::GetBytes([uint32] $first).CopyTo($mbr, 454); [BitConverter]::GetBytes([uint32] $sectors).CopyTo($mbr, 458)
    $file = [IO.File]::Create($Path)
    $file.SetLength(($first + $sectors) * 512)
    $file.Write($mbr, 0, 512); $file.Position = $first * 512; $file.Write($image, 0, $image.Length)
    $file.Dispose()
}

function Add-Stick($Machine, [string] $Path) {
    Invoke-Qmp $Machine.Qmp 'blockdev-add' @{ driver = 'raw'; 'node-name' = 'stick'; file = @{ driver = 'file'; filename = $Path } }
    Invoke-Qmp $Machine.Qmp 'device_add' @{ driver = 'usb-storage'; drive = 'stick'; id = 'usbstick'; bus = 'xhci.0' }
}

function Remove-Stick($Machine) {
    Invoke-Qmp $Machine.Qmp 'device_del' @{ id = 'usbstick' }
    Start-Sleep -Milliseconds 1500
    Invoke-Qmp $Machine.Qmp 'blockdev-del' @{ 'node-name' = 'stick' }
}

# A CD as somebody could make it to get at the files of others, with some archives that are harmless.
function New-LinkedDisc([string] $Path) {
    $folder = Join-Path $artifacts 'disc'
    Remove-Item $folder, $Path -Recurse -ErrorAction SilentlyContinue
    New-Item (Join-Path $folder 'ship/deck') -ItemType Directory -Force | Out-Null
    [IO.File]::WriteAllText((Join-Path $folder 'readme.txt'), 'holiday pictures')
    $bytes = [byte[]]::new(700000); [Random]::new(4).NextBytes($bytes)
    [IO.File]::WriteAllBytes((Join-Path $folder 'ship/deck/noise.bin'), $bytes)
    [IO.File]::WriteAllText((Join-Path $folder 'ship/log.txt'), ("the same line again`n" * 40000))
    Compress-Archive (Join-Path $folder 'ship') (Join-Path $folder 'ship.zip')
    Push-Location $folder
    try {
        tar.exe -czf ship.tgz ship
        if ($LASTEXITCODE) { throw 'tar could not pack the files' }
        & (Join-Path $env:LOCALAPPDATA 'Cosmos/Tools/xorriso/xorriso.exe') -outdev ../links.iso -volid HOLIDAYS -rockridge on -map readme.txt /readme.txt -map ship.zip /ship.zip -map ship.tgz /ship.tgz `
            -lns /mnt/System/volume.db /photo.jpg -lns /mnt/System /album -lns readme.txt /inside.txt -commit 2>&1 | Out-Null
        if ($LASTEXITCODE) { throw 'xorriso could not make the disc' }
    }
    finally { Pop-Location }
}

function Test-Media {
    $stick = Join-Path $artifacts 'stick.img'
    New-StickImage $stick 'BOATS' 'hello from the sea'
    $disc, $blank = (Join-Path $artifacts 'links.iso'), (Join-Path $artifacts 'blank.img')
    New-LinkedDisc $disc
    $file = [IO.File]::Create($blank); $file.SetLength(400MB); $file.Dispose()
    $machine = Start-Machine 'media' -Devices @('-device', 'qemu-xhci,id=xhci'
        '-drive', "file=`"$disc`",if=none,id=links,format=raw,readonly=on", '-device', 'ide-cd,drive=links,bus=ide.2')
    $qmp = $machine.Qmp
    try {
        Invoke-Line $machine 'devices | grep XhciDriver' 0 'the hardware and its drivers'
        Invoke-Line $machine 'devices -a | grep "Board.*no driver"' 0 'parts without a driver'
        Invoke-Line $machine 'devices | grep "Display.*firmware"' 0 'the graphics card works without a driver of its own'
        Save-Screenshot $qmp (Join-Path $artifacts 'media-devices.png')

        # The CD it was started from.
        Invoke-Line $machine 'cd $(mount ISOIMAGE) && ls boot | grep -i sailos' 0 'the files of a CD'
        Invoke-Line $machine 'write new.txt no' 126 'nobody writes to a CD'
        Invoke-Line $machine 'cd ~; eject ISOIMAGE' 0

        # The live user is an administrator, but not even they get to the system through a disc.
        Invoke-Line $machine 'cat /System/volume.db | grep volume' 0 'the file the link leads to'
        Invoke-Line $machine 'mount HOLIDAYS; ls /Media/HOLIDAYS | grep readme' 0 'the second CD'
        Invoke-Line $machine 'ls /Media/HOLIDAYS | grep "photo|album|inside"' 1 'links are not shown'
        Invoke-Line $machine 'cat /Media/HOLIDAYS/photo.jpg' 1 'a link to a file of the system leads nowhere'
        Invoke-Line $machine 'ls /Media/HOLIDAYS/album' 1 'a link to a directory of the system leads nowhere'
        Invoke-Line $machine 'cat /Media/HOLIDAYS/album/volume.db' 1 'and nothing behind it can be read'
        Save-Screenshot $qmp (Join-Path $artifacts 'media-links.png')

        # Packed by Windows, unpacked here.
        $hashes = foreach ($name in 'deck/noise.bin', 'log.txt') { (Get-FileHash (Join-Path $artifacts "disc/ship/$name")).Hash }
        Invoke-Line $machine 'unzip -l /Media/HOLIDAYS/ship.zip | grep noise' 0 'what is in a ZIP file'
        Invoke-Line $machine 'unzip /Media/HOLIDAYS/ship.zip ~; unzip /Media/HOLIDAYS/ship.tgz ~' 0 'a ZIP file and a packed TAR file'
        foreach ($place in 'ship/ship', '"ship (2)/ship"') {
            Invoke-Line $machine "checksum $($place.TrimEnd('"'))/deck/noise.bin$(if ($place[0] -eq '"') { '"' }) | grep -i ^$($hashes[0])" 0 "the contents of $($place.Trim('"'))"
        }
        Invoke-Line $machine "checksum ship/ship/log.txt | grep -i ^$($hashes[1])" 0 'and what was packed well'
        Invoke-Line $machine 'rm -f ship "ship (2)"; eject HOLIDAYS' 0

        # A stick without anything on it.
        Add-Stick $machine $blank
        Start-Sleep -Seconds 3
        foreach ($format in @(@('ext2', 'Penguin'), @('fat', 'SUMMER'))) {
            $clock = [Diagnostics.Stopwatch]::StartNew()
            Invoke-Line $machine "formatstick -t $($format[0]) -n $($format[1]) usb0", 'usb0' 0 "a stick formatted with $($format[0])"
            '      {0:N1} s' -f $clock.Elapsed.TotalSeconds
            Invoke-Line $machine "mount $($format[1]) && beep 440 9000 -o t.wav && cp t.wav /Media/$($format[1]) && mkdir /Media/$($format[1])/Deep && mv /Media/$($format[1])/t.wav /Media/$($format[1])/Deep/u.wav" 0 'files on it'
            Invoke-Line $machine "write /Media/$($format[1])/a.txt first; write /Media/$($format[1])/a.txt second; rm /Media/$($format[1])/a.txt; write /Media/$($format[1])/b.txt last" 0
            Invoke-Line $machine "eject $($format[1])" 0
            Remove-Stick $machine
            Start-Sleep -Seconds 1
            Add-Stick $machine $blank
            Start-Sleep -Seconds 4
            Invoke-Line $machine "mount $($format[1]) && compare t.wav /Media/$($format[1])/Deep/u.wav && grep last /Media/$($format[1])/b.txt" 0 'and they are there again'
            Invoke-Line $machine "ls /Media/$($format[1])/a.txt" 1 'but not the deleted one'
            Invoke-Line $machine "eject $($format[1])" 0
        }
        Remove-Stick $machine

        Add-Stick $machine $stick
        Start-Sleep -Seconds 4
        Save-Screenshot $qmp (Join-Path $artifacts 'media-arrived.png')
        Invoke-Line $machine 'mount BOATS && cat /Media/BOATS/hello.txt | grep sea' 0 'a file on a stick'
        Invoke-Line $machine 'beep 440 10000 -o tone.wav' 0
        $clock = [Diagnostics.Stopwatch]::StartNew()
        Invoke-Line $machine 'cp tone.wav /Media/BOATS' 0 'a large file goes to the stick'
        '      1.8 MiB in {0:N1} s, with the typing' -f $clock.Elapsed.TotalSeconds
        $clock.Restart()
        Invoke-Line $machine 'cp tone.wav here.wav' 0 'the same in memory'
        '      {0:N1} s' -f $clock.Elapsed.TotalSeconds
        Invoke-Line $machine 'compare tone.wav /Media/BOATS/tone.wav' 0 'and is the same there'
        Invoke-Line $machine 'mkdir /Media/BOATS/Harbour; write /Media/BOATS/Harbour/marker.txt written by TheSailOS' 0
        Invoke-Line $machine 'eject BOATS' 0 'the stick can be taken out'
        Remove-Stick $machine
        $beginning = [byte[]]::new(16MB); $file = [IO.File]::OpenRead($stick); [void] $file.Read($beginning, 0, $beginning.Length); $file.Dispose()
        if ([Text.Encoding]::ASCII.GetString($beginning) -cnotmatch 'written by TheSailOS') { throw 'The file is not on the stick' }

        # The same stick again, now on the desktop.
        Show-Console $machine 1
        Wait-Line $machine 'desktop started in' 'the desktop'
        Start-Sleep -Seconds 2
        $machine.X = 640; $machine.Y = 400
        Open-FromMenu $machine 'files'
        Wait-Line $machine 'active=files' 'Files'
        Add-Stick $machine $stick
        Wait-Line $machine 'desktop volume arrived' 'the notification'
        Start-Sleep -Milliseconds 1500
        Send-Click $machine 200 474
        Start-Sleep -Milliseconds 1800
        Save-Screenshot $qmp (Join-Path $artifacts 'media-files.png')
        Show-Console $machine 2
        Invoke-Line $machine 'mount | grep "BOATS.*thesail"' 0 'a click opens the stick'
        Invoke-Line $machine 'compare tone.wav /Media/BOATS/tone.wav; cat /Media/BOATS/Harbour/marker.txt' 0 'everything is still there'

        # Pulled out while a command writes to it.
        Send-Text $qmp "while true; do cp tone.wav /Media/BOATS/again.wav; rm /Media/BOATS/again.wav; done &`n"
        [void] (Wait-Event $machine 'the background job')
        Start-Sleep -Seconds 2
        Remove-Stick $machine
        Wait-Line $machine 'desktop volume lost' 'the message about the lost stick'
        Invoke-Line $machine 'ls /Media/BOATS' 1 'a stick that was pulled out is gone'
        Invoke-Line $machine 'write after.txt still here && cat after.txt | grep still' 0 'the system goes on'
        Show-Console $machine 1
        Start-Sleep -Seconds 1
        Save-Screenshot $qmp (Join-Path $artifacts 'media-lost.png')
        $log = Get-Content $machine.Log -Raw
        if ($log -cmatch $faultPattern) { throw "Kernel fault: '$($Matches[0])'" }
        if ($log -match 'desktop error \w+') { throw "The desktop reported '$($Matches[0])'" }
        'PASS  no fault and no error on the desktop'
    }
    catch {
        if (-not $machine.Process.HasExited) { Save-Screenshot $qmp (Join-Path $artifacts 'media-failed.png') }
        throw
    }
    finally {
        Stop-Machine $machine
        Remove-Item $stick, $disc, $blank -ErrorAction SilentlyContinue
    }
}

# A sine of 480 Hz in 16-bit stereo at 48 kHz: one wave is exactly 100 frames, so it can be put together from copies.
function New-Song([int] $Seconds) {
    $wave = [byte[]]::new(400)
    for ($i = 0; $i -lt 100; $i++) {
        $sample = [BitConverter]::GetBytes([int16] (12000 * [Math]::Sin(2 * [Math]::PI * $i / 100)))
        $sample.CopyTo($wave, 4 * $i); $sample.CopyTo($wave, 4 * $i + 2)
    }

    $length = $Seconds * 192000
    $song = [byte[]]::new(44 + $length)
    [Text.Encoding]::ASCII.GetBytes('RIFF').CopyTo($song, 0); [BitConverter]::GetBytes([int] ($length + 36)).CopyTo($song, 4)
    [Text.Encoding]::ASCII.GetBytes('WAVEfmt ').CopyTo($song, 8); [BitConverter]::GetBytes([int] 16).CopyTo($song, 16)
    [byte[]] (1, 0, 2, 0) | ForEach-Object { $at = 20 } { $song[$at++] = $_ }
    [BitConverter]::GetBytes([int] 48000).CopyTo($song, 24); [BitConverter]::GetBytes([int] 192000).CopyTo($song, 28)
    $song[32] = 4; $song[34] = 16
    [Text.Encoding]::ASCII.GetBytes('data').CopyTo($song, 36); [BitConverter]::GetBytes([int] $length).CopyTo($song, 40)
    for ($at = 0; $at -lt $length; $at += 400) { [Buffer]::BlockCopy($wave, 0, $song, 44 + $at, 400) }
    , $song
}

# How strong a tone is in each 20 ms of a recording.
function Get-ToneLevels([string] $Path, [double] $Frequency) {
    if (-not ('SailSound' -as [type])) {
        Add-Type -TypeDefinition @'
public static class SailSound
{
    public static double[] Levels(byte[] file, double frequency)
    {
        int rate = System.BitConverter.ToInt32(file, 24), size = rate / 50;
        var levels = new double[(file.Length - 44) / 4 / size];
        for (int part = 0; part < levels.Length; part++)
        {
            double real = 0, imaginary = 0;
            for (int i = 0; i < size; i++)
            {
                double sample = System.BitConverter.ToInt16(file, 44 + 4 * (part * size + i)), angle = 2 * System.Math.PI * frequency * i / rate;
                real += sample * System.Math.Cos(angle); imaginary += sample * System.Math.Sin(angle);
            }
            levels[part] = 2 * System.Math.Sqrt(real * real + imaginary * imaginary) / size;
        }
        return levels;
    }
}
'@
    }

    , [SailSound]::Levels([IO.File]::ReadAllBytes($Path), $Frequency)
}

function Test-Sound {
    # This password exists only on the disk image made here.
    $admin = 'harbour master 1'
    $disk, $stick = (Join-Path $artifacts 'sound.img'), (Join-Path $artifacts 'music.img')
    $first, $second = (Join-Path $artifacts 'sound-1.wav'), (Join-Path $artifacts 'sound-2.wav')
    Remove-Item $disk, $first, $second -ErrorAction SilentlyContinue
    & (Join-Path $qemuHome 'bin/qemu-img.exe') create -q -f raw $disk 300M
    if ($LASTEXITCODE) { throw 'qemu-img could not create the disk image' }
    New-StickImage $stick 'MUSIC' 'songs' (New-Song 60)
    $machine = Start-Machine 'sound-1-live' $disk
    try {
        Invoke-Line $machine 'setupdisk sata0', 'sata0' 0 'setupdisk sata0'
        Send-Text $machine.Qmp "reboot`n"
        if (-not $machine.Process.WaitForExit($TimeoutSeconds * 1000)) { throw 'reboot did not restart the machine' }
    }
    finally { Stop-Machine $machine }

    $machine = Start-Machine 'sound-2' $disk -Devices @('-device', 'qemu-xhci,id=xhci'
        '-audiodev', "wav,id=snd1,path=`"$first`"", '-device', 'intel-hda,id=card1', '-device', 'hda-duplex,audiodev=snd1,bus=card1.0'
        '-audiodev', "wav,id=snd2,path=`"$second`"", '-device', 'intel-hda,id=card2', '-device', 'hda-duplex,audiodev=snd2,bus=card2.0')
    $qmp = $machine.Qmp
    try {
        # Enter twice makes the default account. Its password is known to everybody, so no other user gets it.
        Invoke-Line $machine '', '' started 'the default account'
        Invoke-Line $machine 'whoami | grep thesail' 0 'its name'
        Add-Stick $machine $stick
        Start-Sleep -Seconds 4
        Invoke-Line $machine 'mount MUSIC; volume 100; memory' 0 'a stick with music'

        # Music, a large copy from the same stick and a tone, all at once.
        Invoke-Line $machine 'play /Media/MUSIC/SONG.WAV' 0 'music from the stick'
        Start-Sleep -Seconds 1
        $clock = [Diagnostics.Stopwatch]::StartNew()
        Invoke-Line $machine 'cp /Media/MUSIC/SONG.WAV song.wav && echo copied' 0 'a large copy while the music plays'
        '      11 MiB in {0:N1} s' -f $clock.Elapsed.TotalSeconds
        Invoke-Line $machine 'beep 1500 600' 0 'a tone over the music'
        Invoke-Line $machine 'cp song.wav again.wav &' 0 'a copy in the background'
        $clock.Restart()
        Invoke-Line $machine 'write a.txt x; cat a.txt' 0 'others use the disk meanwhile'
        '      {0:N1} s' -f $clock.Elapsed.TotalSeconds
        Invoke-Line $machine 'compare /Media/MUSIC/SONG.WAV song.wav' 0 'the copy is the same'

        # Cancelled in the middle.
        Send-Text $qmp "cp song.wav fourth.wav`n"
        Start-Sleep -Milliseconds 700
        Send-Key $qmp 'ctrl', 'c'
        if ((Wait-Event $machine 'the cancelled copy') -ne 130) { throw 'Ctrl+C did not end the copy' }
        Invoke-Line $machine 'ls | grep fourth' 1 'nothing is left of a cancelled copy'
        Invoke-Line $machine 'ls /System/Transfers | wc -l | grep 0' 0 'and nothing aside'

        # The other card takes over.
        Invoke-Line $machine 'settings sound.card 1' 0 'another sound card'
        Start-Sleep -Seconds 4
        Invoke-Line $machine 'stopaudio' 0
        Invoke-Line $machine 'memory' 0
        Save-Screenshot $qmp (Join-Path $artifacts 'sound-memory.png')
        Invoke-Line $machine 'seq 60 > n; for i in $(cat n); do beep 700 20; done; memory' 0 'sixty short tones'
        Save-Screenshot $qmp (Join-Path $artifacts 'sound-end.png')
    }
    catch {
        if (-not $machine.Process.HasExited) { Save-Screenshot $qmp (Join-Path $artifacts 'sound-failed.png') }
        throw
    }
    finally {
        Stop-Machine $machine
        Remove-Item $disk, $stick -ErrorAction SilentlyContinue
    }

    $music, $tone = (Get-ToneLevels $first 480), (Get-ToneLevels $first 1500)
    $playing = @(0..($music.Length - 1) | Where-Object { $music[$_] -gt 1000 })
    if ($playing.Count -lt 500) { throw "The first card has played only $($playing.Count / 50) s of music" }
    $gaps = @($playing[0]..$playing[-1] | Where-Object { $music[$_] -lt 1000 }).Count
    '      {0:N1} s of music on the first card, {1} ms of silence in it' -f ($playing.Count / 50), ($gaps * 20)
    if ($gaps -gt 25) { throw "The music was silent for $($gaps * 20) ms" }
    $both = @($playing | Where-Object { $tone[$_] -gt 1000 }).Count
    if ($both -lt 20) { throw "The tone was heard over the music for $($both * 20) ms only" }
    'PASS  the music goes on during the copy, and the tone is heard over it'
    $other = @((Get-ToneLevels $second 480) | Where-Object { $_ -gt 1000 }).Count
    if ($other -lt 100) { throw "The second card has played only $($other / 50) s" }
    'PASS  the second card goes on with the music'
}

function Test-Programs {
    $sound = Join-Path $artifacts 'programs.wav'
    Remove-Item $sound -ErrorAction SilentlyContinue
    # Mouse and keyboard are on USB here, on PS/2 in all other machines. QEMU gives the input to the newest devices.
    $machine = Start-Machine 'programs' -Console 1 -Devices @(
        '-device', 'qemu-xhci', '-device', 'usb-mouse', '-device', 'usb-kbd'
        '-audiodev', "wav,id=snd,path=`"$sound`"", '-device', 'intel-hda', '-device', 'hda-duplex,audiodev=snd')
    $qmp = $machine.Qmp
    try {
        Wait-Line $machine 'desktop started in' 'the desktop'
        Start-Sleep -Seconds 2
        $machine.X = 640; $machine.Y = 400

        # Two numbers and their sum. The formula goes with the cursor.
        Open-FromMenu $machine 'spreadsheet'
        Wait-Line $machine 'active=sheets' 'the spreadsheet'
        Start-Sleep -Milliseconds 1200
        Send-Text $qmp "12`n30`n=A1*A2`n=SUM(A1:A3)`n"
        Start-Sleep -Milliseconds 700
        Save-Screenshot $qmp (Join-Path $artifacts 'programs-sheet.png')
        Send-Click $machine 640 144
        Send-Text $qmp 'cargo'
        Send-Key $qmp 'ctrl', 's'
        Wait-Line $machine 'sheets saved a file' 'the saved sheet'
        Send-Key $qmp 'alt', 'q'
        Wait-Line $machine 'windows=0'
        'PASS  the spreadsheet calculates and saves'

        Open-FromMenu $machine 'paint'
        Wait-Line $machine 'active=paint' 'paint'
        Start-Sleep -Milliseconds 1500
        Send-Drag $machine 500 300 700 420
        Send-Drag $machine 700 420 860 280
        Start-Sleep -Milliseconds 700
        Save-Screenshot $qmp (Join-Path $artifacts 'programs-paint.png')
        Send-Click $machine 640 137
        Send-Text $qmp 'boat'
        Send-Key $qmp 'ctrl', 's'
        Wait-Line $machine 'paint saved a file' 'the saved picture'
        Send-Key $qmp 'alt', 'q'
        Wait-Line $machine 'windows=0'
        'PASS  paint draws and saves'

        Open-FromMenu $machine 'notes'
        Wait-Line $machine 'notes loaded' 'the notes'
        Start-Sleep -Milliseconds 700
        Send-Key $qmp 'ctrl', 'n'
        Start-Sleep -Milliseconds 1200
        Send-Text $qmp "Before the storm`nreef the sails"
        Wait-Line $machine 'notes saved' 'the note that saves itself'
        Save-Screenshot $qmp (Join-Path $artifacts 'programs-notes.png')
        Send-Key $qmp 'alt', 'q'
        Wait-Line $machine 'windows=0'
        'PASS  a note saves itself'

        # The files from the shell, and an alarm that rings in the next minute.
        Show-Console $machine 2
        [void](Wait-Event $machine 'the session on the text console')
        Invoke-Line $machine 'grep "SUM" cargo.csv && grep "=A1\*A2" cargo.csv' 0 'the sheet as a file'
        Invoke-Line $machine 'test -f boat.png && checksum boat.png' 0 'the picture as a file'
        Invoke-Line $machine 'grep storm Notes/note-1.txt' 0 'the note as a file'
        Invoke-Line $machine 'beep 440 3000 -o tone.wav' 0
        Invoke-Line $machine 'calendar -a $(date | cut -f 1 -d " ") regatta; calendar | grep regatta' 0 'an entry in the calendar'
        Invoke-Line $machine 'settime 2030-05-05 10:29 && alarm 10:30 watch' 0 'an alarm in the next minute'
        Show-Console $machine 1

        Open-FromMenu $machine 'calendar'
        Wait-Line $machine 'active=calendar' 'the calendar'
        Start-Sleep -Milliseconds 1500
        Save-Screenshot $qmp (Join-Path $artifacts 'programs-calendar.png')
        Send-Key $qmp 'alt', 'q'
        Open-FromMenu $machine 'clock'
        Wait-Line $machine 'active=clock' 'the clock'
        Start-Sleep -Milliseconds 1500
        Save-Screenshot $qmp (Join-Path $artifacts 'programs-clock.png')
        Wait-Line $machine 'desktop notification' 'the alarm'
        Start-Sleep -Milliseconds 700
        Save-Screenshot $qmp (Join-Path $artifacts 'programs-alarm.png')
        Send-Key $qmp 'alt', 'q'
        Wait-Line $machine 'windows=0'
        'PASS  the calendar and the clock open, and the alarm rings'

        Start-Sleep -Seconds 9 # until it is quiet again
        Open-FromMenu $machine 'music'
        Wait-Line $machine 'active=player' 'the player'
        Start-Sleep -Milliseconds 1200
        Send-Key $qmp 'spc'
        Wait-Line $machine 'player plays' 'the sound'
        Start-Sleep -Milliseconds 1200
        Save-Screenshot $qmp (Join-Path $artifacts 'programs-player.png')
        Start-Sleep -Seconds 3
        Send-Key $qmp 'alt', 'q'
        Wait-Line $machine 'windows=0'

        Open-FromMenu $machine 'snake'
        Wait-Line $machine 'active=snake' 'snake'
        Start-Sleep -Milliseconds 900
        foreach ($key in 'up', 'left', 'down') { Send-Key $qmp $key; Start-Sleep -Milliseconds 400 }
        Save-Screenshot $qmp (Join-Path $artifacts 'programs-snake.png')
        Send-Key $qmp 'alt', 'q'
        Open-FromMenu $machine 'tetris'
        Wait-Line $machine 'active=tetris' 'tetris'
        Start-Sleep -Milliseconds 900
        foreach ($key in 'left', 'left', 'left', 'spc', 'up', 'right', 'right', 'spc', 'spc') { Send-Key $qmp $key; Start-Sleep -Milliseconds 60 }
        Start-Sleep -Milliseconds 400
        Save-Screenshot $qmp (Join-Path $artifacts 'programs-tetris.png')
        Send-Key $qmp 'alt', 'q'
        Wait-Line $machine 'game result saved' 'the result of tetris'
        Open-FromMenu $machine '2048'
        Wait-Line $machine 'active=2048' '2048'
        Start-Sleep -Milliseconds 900
        1..6 | ForEach-Object { foreach ($key in 'left', 'down') { Send-Key $qmp $key; Start-Sleep -Milliseconds 40 } }
        Start-Sleep -Milliseconds 500
        Save-Screenshot $qmp (Join-Path $artifacts 'programs-2048.png')
        Send-Key $qmp 'alt', 'q'
        Open-FromMenu $machine 'minesweeper'
        Wait-Line $machine 'active=minesweeper' 'minesweeper'
        Start-Sleep -Milliseconds 900
        foreach ($key in 'up', 'spc') { Send-Key $qmp $key; Start-Sleep -Milliseconds 300 }
        Start-Sleep -Milliseconds 500
        Save-Screenshot $qmp (Join-Path $artifacts 'programs-mines.png')
        Send-Key $qmp 'alt', 'q'
        Open-FromMenu $machine 'tic-tac'
        Wait-Line $machine 'active=tictactoe' 'tic-tac-toe'
        Start-Sleep -Milliseconds 900
        foreach ($key in '5', '1', '9') { Send-Key $qmp $key; Start-Sleep -Milliseconds 200 }
        Start-Sleep -Milliseconds 400
        Save-Screenshot $qmp (Join-Path $artifacts 'programs-tictactoe.png')
        Send-Key $qmp 'alt', 'q'
        Wait-Line $machine 'windows=0'
        Show-Console $machine 2
        Invoke-Line $machine 'grep tetris .scores' 0 'the best results as a file'
        Send-Key $qmp 'num_lock'; Send-Key $qmp 'up'
        Invoke-Line $machine '' 0 'the arrows of a USB keyboard with Num Lock on'
        'PASS  five games open and take the keys'

        if ((Get-Content $machine.Log -Raw) -match 'desktop error \w+|desktop \w+ failed: \w+|calendar failed') { throw "The desktop reported '$($Matches[0])'" }
        Select-String -Path $machine.Log -Pattern 'desktop frames=.*' | Select-Object -Last 2 | ForEach-Object { "      $($_.Matches[0].Value)" }
        Send-Text $qmp "shutdown`n"
        if (-not $machine.Process.WaitForExit($TimeoutSeconds * 1000)) { throw 'shutdown did not turn the machine off' }
    }
    catch {
        if (-not $machine.Process.HasExited) { Save-Screenshot $qmp (Join-Path $artifacts 'programs-failed.png') }
        throw
    }
    finally {
        Stop-Machine $machine
    }

    # The tones of the alarm are short: 0.11 s.
    $tones = @(Measure-Sound $sound -MinimumPieces 2)
    $frequencies = @($tones | ForEach-Object { [int] (50 * $_.Crossings / $_.Pieces) })
    if (-not ($frequencies | Where-Object { [Math]::Abs($_ - 440) -le 10 })) { throw "The player was not heard. Recorded: $($frequencies -join ', ') Hz" }
    if (@($frequencies | Where-Object { [Math]::Abs($_ - 988) -le 30 }).Count -lt 12) { throw "The alarm was not heard. Recorded: $($frequencies -join ', ') Hz" }
    "PASS  the sound card played the alarm and the player: $($frequencies.Count) tones"
}

function Test-Soak {
    $machine = Start-Machine "soak-$Accelerator" -Console 1
    $qmp = $machine.Qmp
    try {
        Wait-Line $machine 'desktop started in' 'the desktop'
        Start-Sleep -Seconds 2
        $machine.X = 640; $machine.Y = 400
        $menus = 0
        $end = (Get-Date).AddMinutes($SoakMinutes)

        for ($round = 1; (Get-Date) -lt $end; $round++) {
            # Two windows from the dock: open, drag to an edge and away again, switch, close.
            Send-Click $machine 640 738
            Send-Click $machine 714 738
            Send-Key $qmp 'alt', 'w'
            Send-Key $qmp 'alt', 's'
            Send-Drag $machine 640 200 3 (300 + ($round % 4) * 40)
            Send-Drag $machine 200 92 (400 + ($round % 5) * 30) 200
            Send-Key $qmp 'alt', 'tab'

            Send-Key $qmp 'meta_l'; $menus++
            Start-Sleep -Milliseconds 300
            Send-Text $qmp 'rend'
            Send-Key $qmp 'esc'
            Send-Key $qmp 'alt', "$(1 + $round % 4)"
            Send-Key $qmp 'alt', '1'
            if ($round % 5 -eq 0) {
                # Day and night draw everything anew.
                Send-Click $machine 1122 38
                Start-Sleep -Milliseconds 500
                Send-Click $machine $(if ($round % 10) { 1166 } else { 1015 }) 148
                Send-Key $qmp 'esc'
            }

            Send-Key $qmp 'alt', 'q'
            Send-Key $qmp 'alt', 'q'
            if ($round % 3 -eq 0) {
                # The settings have the most controls of all windows.
                Send-Click $machine 862 738
                Open-FromMenu $machine ('wallp', 'network', 'security', 'users', 'colours')[($round / 3) % 5]; $menus++
                Start-Sleep -Milliseconds 700
                Send-Key $qmp 'alt', 'q'
            }

            if ($round % 4 -eq 0) {
                # The history grows all the time, and the timeline looks at all of it. The others need large pictures and timers.
                Open-FromMenu $machine ('time machine', 'browser', 'paint', 'calendar', 'snake', '2048', 'spreadsheet')[($round / 4) % 7]; $menus++
                Start-Sleep -Milliseconds 800
                1..4 | ForEach-Object { Send-Key $qmp 'left' }
                Send-Key $qmp 'alt', 'q'
            }

            if ($round % 2 -eq 0) {
                # A terminal starts a process and writes much, the files read the disk.
                Send-Click $machine 566 738
                Start-Sleep -Milliseconds 800
                Send-Text $qmp "seq 300; seq $round > soak.txt; cp soak.txt copy.txt; rm copy.txt; undo`n"
                Start-Sleep -Milliseconds 500
                Send-Text $qmp "exit`n"
                Start-Sleep -Milliseconds 500
                Send-Click $machine 492 738
                Start-Sleep -Milliseconds 500
                Send-Key $qmp 'down'; Send-Key $qmp 'ret'
                Send-Key $qmp 'alt', 'q'
            }

            $log = Get-Content $machine.Log -Raw
            if ($log -cmatch $faultPattern) { throw "Kernel fault after $round rounds: '$($Matches[0])'. See $($machine.Log)" }
            if ($log -match 'desktop error \w+') { throw "The desktop reported '$($Matches[0])' after $round rounds. See $($machine.Log)" }
            # With as much memory as the README asks for, each window has to open. With less a few may be refused, but nothing else may happen.
            $refused = [regex]::Matches($log, 'desktop \w+ failed: \w+').Count
            if ($refused -gt $(if ($MemoryMB -lt 512) { 3 } else { 0 })) { throw "$refused windows did not open after $round rounds. See $($machine.Log)" }
            if ($machine.Process.HasExited) { throw "The virtual machine exited after $round rounds. See $($machine.Log)" }
        }

        # On a busy computer the desktop is behind with its work. Late is not lost, but more than a minute is too much.
        $clock = [Diagnostics.Stopwatch]::StartNew()
        do {
            Start-Sleep -Seconds 6
            $log = Get-Content $machine.Log -Raw
            $counted = [regex]::Matches($log, 'desktop menu').Count
        } while ($counted -lt $menus -and $clock.Elapsed.TotalSeconds -lt 60)
        if ($clock.Elapsed.TotalSeconds -gt 8) { '      the desktop was {0:N0} s behind' -f $clock.Elapsed.TotalSeconds }
        Save-Screenshot $qmp (Join-Path $artifacts "soak-$Accelerator.png")
        $reports = [regex]::Matches($log, 'desktop frames=(\d+) average=([\d.]+) ms max=([\d.]+) ms memory=(\d+) MiB collections=(\d+)')
        $frames = ($reports | ForEach-Object { [int] $_.Groups[1].Value } | Measure-Object -Sum).Sum
        if ($counted -ne $menus) { throw "The menu was asked for $menus times and opened $counted times. See $($machine.Log)" }
        "PASS  $SoakMinutes min ($Accelerator, $MemoryMB MB): $round rounds, $frames frames, the menu opened $counted of $menus times, $refused windows refused"
        # The least memory between two collections is what is really in use.
        $floor = $reports | Group-Object { $_.Groups[5].Value } | ForEach-Object { ($_.Group | ForEach-Object { [int] $_.Groups[4].Value } | Measure-Object -Minimum).Minimum }
        "      memory after each collection: $($floor -join ', ') MiB"
        if ($floor.Count -ge 6 -and $floor[-1] -gt 1.2 * $floor[2]) { throw "The memory in use grows from $($floor[2]) to $($floor[-1]) MiB" }
        '      slowest frame: {0} ms, most memory: {1} MiB' -f `
            ($reports | ForEach-Object { [double]::Parse($_.Groups[3].Value, [cultureinfo]::InvariantCulture) } | Measure-Object -Maximum).Maximum,
            ($reports | ForEach-Object { [int] $_.Groups[4].Value } | Measure-Object -Maximum).Maximum
    }
    finally {
        Stop-Machine $machine
    }
}

# The first start of a computer: a disk is prepared on the screen, and the size of the screen is chosen.
function Test-Setup {
    $disk = Join-Path $artifacts 'setup.img'
    $file = [IO.File]::Create($disk); $file.SetLength(256MB); $file.Dispose()
    $machine = Start-Machine 'setup-1-new' $disk -Console 1
    $qmp = $machine.Qmp
    try {
        Wait-Line $machine 'desktop setup' 'the setup before the desktop'
        Wait-Line $machine 'desktop started in'
        Start-Sleep -Seconds 2
        Save-Screenshot $qmp (Join-Path $artifacts 'setup-new.png')
        if ((Get-Content $machine.Log -Raw) -match 'desktop session started') { throw 'The desktop did not wait for the setup' }
        # The wrong name erases nothing.
        Send-Text $qmp "sata1`n"
        Start-Sleep -Seconds 1
        if ((Get-Content $machine.Log -Raw) -match 'setup prepared') { throw 'The setup did not ask for the right name' }
        1..5 | ForEach-Object { Send-Key $qmp 'backspace' }
        Send-Text $qmp "sata0`n"
        Wait-Line $machine 'setup prepared a disk' 'the prepared disk'
        'PASS  a new disk is prepared on the screen, after its name was typed'
        Start-Sleep -Seconds 1
        Save-Screenshot $qmp (Join-Path $artifacts 'setup-done.png')
        $machine.X = 640; $machine.Y = 400
        Send-Click $machine 640 457
        Wait-Line $machine 'desktop restarts' 'the restart'
        if (-not $machine.Process.WaitForExit($TimeoutSeconds * 1000)) { throw 'The computer did not restart' }
        'PASS  the button restarts the computer'
    }
    finally { Stop-Machine $machine }

    $machine = Start-Machine 'setup-2-disk' $disk -Console 1 -BootEntry 3
    $qmp = $machine.Qmp
    try {
        if ((Get-Content $machine.Log -Raw) -notmatch "$readyPattern, new") { throw 'The system does not use the disk' }
        Wait-Line $machine 'desktop screen 1600x900' 'the size from the boot menu'
        Wait-Line $machine 'desktop login' 'the first login'
        Wait-Line $machine 'desktop started in'
        Start-Sleep -Seconds 2
        Save-Screenshot $qmp (Join-Path $artifacts 'setup-first-user.png')
        Send-Key $qmp 'ret'
        Wait-Line $machine 'desktop session started' 'the desktop of the first user'
        'PASS  the next start uses the disk, creates the first user, and has the size from the boot menu'
        Start-Sleep -Seconds 2
        $machine.X = 800; $machine.Y = 450
        Open-FromMenu $machine 'about'
        Wait-Line $machine 'active=about placement=Normal'
        Start-Sleep -Seconds 1
        Save-Screenshot $qmp (Join-Path $artifacts 'setup-about.png')
        Send-Key $qmp 'f11'
        Wait-Line $machine 'active=about placement=FullScreen' 'the window on the whole screen'
        Start-Sleep -Seconds 1
        Save-Screenshot $qmp (Join-Path $artifacts 'setup-full-screen.png')
        Send-Key $qmp 'f11'
        Wait-Line $machine 'active=about placement=Normal' 'the window at its old place'
        'PASS  F11 gives a window the whole screen and takes it back'
    }
    finally { Stop-Machine $machine }

    $machine = Start-Machine 'setup-3-vmware' -Console 1 -Devices '-vga', 'vmware'
    $qmp = $machine.Qmp
    try {
        Wait-Line $machine 'desktop screen \d+x\d+, [1-9]\d* sizes' 'a screen that can be switched'
        Wait-Line $machine 'desktop started in'
        Start-Sleep -Seconds 2
        $machine.X = 512; $machine.Y = 384
        Open-FromMenu $machine 'displ'
        Wait-Line $machine 'active=settings placement=Normal' 'the settings of the screen'
        Start-Sleep -Seconds 1
        Save-Screenshot $qmp (Join-Path $artifacts 'setup-vmware.png')
        Send-Click $machine 878 192
        Wait-Line $machine 'desktop asks' 'the question for an administrator'
        Start-Sleep -Milliseconds 500
        Send-Key $qmp 'ret'
        Start-Sleep -Seconds 1
        Send-Click $machine 483 448
        Wait-Line $machine 'desktop screen 1680x1050' 'the larger screen'
        Start-Sleep -Seconds 2
        Save-Screenshot $qmp (Join-Path $artifacts 'setup-vmware-large.png')
        # The pointer reaches the new corner, and the text console fills the screen too.
        $machine.X = 840; $machine.Y = 525
        Send-Click $machine 1634 38
        Wait-Line $machine 'panel=session' 'the button in the new corner'
        Show-Console $machine 2
        [void](Wait-Event $machine 'the session on the text console')
        Invoke-Line $machine 'test $(settings screen.width) = 1680' 0 'the size in the settings'
        Save-Screenshot $qmp (Join-Path $artifacts 'setup-vmware-console.png')
        Send-Key $qmp 'alt', 'f1'
        Start-Sleep -Seconds 2
        Save-Screenshot $qmp (Join-Path $artifacts 'setup-vmware-back.png')
        'PASS  the settings switch the screen of VMware to another size'
    }
    finally { Stop-Machine $machine }
}

# Installs the system on a disk and starts the computer from it, without the disc.
function Test-Install {
    $disk = Join-Path $artifacts 'install.img'
    $file = [IO.File]::Create($disk); $file.SetLength(1GB); $file.Dispose()
    $machine = Start-Machine 'install-1-disc' $disk -Console 1
    $qmp = $machine.Qmp
    try {
        Wait-Line $machine 'desktop started in'
        Start-Sleep -Seconds 2
        $clock = [Diagnostics.Stopwatch]::StartNew()
        Send-Text $qmp "sata0`n"
        Start-Sleep -Seconds 4
        Save-Screenshot $qmp (Join-Path $artifacts 'install-working.png')
        Wait-Line $machine 'setup prepared a disk to start from' 'the installed system'
        'PASS  the system is installed on a disk in {0:F0} s' -f $clock.Elapsed.TotalSeconds
        Start-Sleep -Seconds 1
        Save-Screenshot $qmp (Join-Path $artifacts 'install-done.png')
    }
    finally { Stop-Machine $machine }

    $machine = Start-Machine 'install-2-bios' $disk -Console 1 -NoDisc
    $qmp = $machine.Qmp
    try {
        if ((Get-Content $machine.Log -Raw) -notmatch "$readyPattern, new") { throw 'The system does not use its disk' }
        Wait-Line $machine 'desktop login'
        Wait-Line $machine 'desktop started in'
        Start-Sleep -Seconds 2
        Send-Key $qmp 'ret'
        Wait-Line $machine 'desktop session started' 'the desktop of the first user'
        'PASS  the computer starts from the disk with a BIOS, without the disc'
        # The settings write the size of the screen into the menu of the boot loader.
        Send-Key $qmp 'alt', 'f2'; $machine.Console = 2
        Start-Sleep -Seconds 1
        Send-Text $qmp "thesail`nthesail`n"
        [void](Wait-Event $machine 'the login')
        Invoke-Line $machine 'disks | grep "boot loader"' 0 'the partition of the boot loader'
        Invoke-Line $machine 'settings screen.width 1600; settings screen.height 900' 0
        Invoke-Line $machine 'updatesystem' 1 'an update without a disc'
        Send-Text $qmp "shutdown`n"
        if (-not $machine.Process.WaitForExit($TimeoutSeconds * 1000)) { throw 'shutdown did not turn the machine off' }
    }
    finally { Stop-Machine $machine }

    # With the disc in the drive the system on the disk can be updated; it is the same one here.
    $firmware = @((Join-Path $qemuHome 'share/qemu/edk2-x86_64-code.fd'), 'C:/Program Files/qemu/share/edk2-x86_64-code.fd') | Where-Object { Test-Path $_ } | Select-Object -First 1
    if ($firmware) {
        $machine = Start-Machine 'install-3-uefi' $disk -Console 1 -NoDisc -Firmware $firmware
        $qmp = $machine.Qmp
        try {
            Wait-Line $machine 'desktop screen 1600x900' 'the size from the settings'
            Wait-Line $machine 'desktop login'
            Start-Sleep -Seconds 2
            Save-Screenshot $qmp (Join-Path $artifacts 'install-uefi.png')
            'PASS  the computer starts from the disk with UEFI, in the size from the settings'
        }
        finally { Stop-Machine $machine }
    }
    else { 'SKIP  no firmware for UEFI at hand' }

    # A disc with another version: the number stands in the kernel as text.
    $new = Join-Path $artifacts 'install-new.iso'
    $bytes = [IO.File]::ReadAllBytes($iso)
    $text = [Text.Encoding]::Latin1.GetString($bytes)
    $version = [Text.Encoding]::Latin1.GetString([Text.Encoding]::Unicode.GetBytes('1.0.0-alpha.1'))
    for ($at = $text.IndexOf($version, [StringComparison]::Ordinal); $at -ge 0; $at = $text.IndexOf($version, $at + 1, [StringComparison]::Ordinal)) { $bytes[$at + $version.Length - 2] = [byte][char]'2' }
    [IO.File]::WriteAllBytes($new, $bytes)
    $text = $null; $bytes = $null
    $machine = Start-Machine 'install-4-update' $disk -Console 2 -NewDisc $new
    try {
        Send-Text $machine.Qmp "thesail`nthesail`n"
        [void](Wait-Event $machine 'the login')
        Invoke-Line $machine 'updatesystem' 0 'the system of the disc goes onto the disk'
        Invoke-Line $machine 'updatesystem' 0 'the same one again changes nothing'
        Save-Screenshot $machine.Qmp (Join-Path $artifacts 'install-update.png')
        Send-Text $machine.Qmp "shutdown`n"
        if (-not $machine.Process.WaitForExit($TimeoutSeconds * 1000)) { throw 'shutdown did not turn the machine off' }
    }
    finally { Stop-Machine $machine }
    $machine = Start-Machine 'install-5-new' $disk -Console 2 -NoDisc
    try {
        Send-Text $machine.Qmp "thesail`nthesail`n"
        [void](Wait-Event $machine 'the login with the old account')
        Invoke-Line $machine 'about | grep "1.0.0-alpha.2"' 0 'the version of the new system'
        'PASS  the computer starts the new system with the old files'
    }
    finally { Stop-Machine $machine }

    # The disc written to a stick. The stick itself must not be offered.
    # A disk of its own: the machine before may still be letting go of the other one.
    $disk = Join-Path $artifacts 'install-stick.img'
    $file = [IO.File]::Create($disk); $file.SetLength(1GB); $file.Dispose()
    $machine = Start-Machine 'install-6-stick' $disk -Console 1 -NoDisc -Devices @(
        '-drive', "file=`"$iso`",if=none,id=stick,format=raw,readonly=on", '-device', 'qemu-xhci', '-device', 'usb-storage,drive=stick,bootindex=0')
    try {
        Wait-Line $machine 'desktop started in'
        Start-Sleep -Seconds 2
        Save-Screenshot $machine.Qmp (Join-Path $artifacts 'install-stick.png')
        Send-Text $machine.Qmp "sata0`n"
        Wait-Line $machine 'setup prepared a disk to start from' 'the system from the stick'
        'PASS  a stick installs the system too'
    }
    finally { Stop-Machine $machine; Remove-Item $new }
}

# Runs one part of the tests in a process of its own.
function Start-Part([string] $Name) {
    $output = Join-Path $artifacts "test-$Name.txt"
    $arguments = '-NoProfile', '-File', "`"$PSCommandPath`"", '-Test', $Name, '-Accelerator', $Accelerator,
        '-TimeoutSeconds', $TimeoutSeconds, '-MemoryMB', $MemoryMB
    if ($Show) { $arguments += '-Show' }
    $process = Start-Process pwsh -PassThru -NoNewWindow -ArgumentList $arguments `
        -RedirectStandardOutput $output -RedirectStandardError "$output.err"
    [void] $process.Handle # without this the exit code is lost
    @{ Name = $Name; Process = $process; Output = $output }
}

if ($SoakMinutes -gt 0) {
    Test-Soak
}
elseif ($Test -ne 'All') {
    & "Test-$Test"
}
else {
    # Alone, because "cosmos run" lets QEMU reserve 1 GB more than the other machines need.
    '--- Boot'
    Test-Boot
    # Five machines at a time; the others begin when one is done. The shell is the shortest.
    $jobs = @(foreach ($name in 'Shell', 'Desktop', 'Settings', 'Security', 'Services') { Start-Part $name })
    $jobs[0].Process.WaitForExit()
    $jobs += Start-Part 'Apps'
    $jobs[1].Process.WaitForExit()
    $jobs += Start-Part 'History'
    $jobs[4].Process.WaitForExit()
    $jobs += Start-Part 'Programs'
    $jobs[3].Process.WaitForExit()
    $jobs += Start-Part 'Web'
    $jobs[2].Process.WaitForExit()
    $jobs += Start-Part 'Remote'
    $jobs[5].Process.WaitForExit()
    $jobs += Start-Part 'Media'
    $jobs[6].Process.WaitForExit()
    $jobs += Start-Part 'Sound'
    $jobs[7].Process.WaitForExit()
    $jobs += Start-Part 'Screen'
    $jobs[8].Process.WaitForExit()
    $jobs += Start-Part 'Packages'
    $jobs[9].Process.WaitForExit()
    $jobs += Start-Part 'Setup'
    $jobs[10].Process.WaitForExit()
    $jobs += Start-Part 'Install'
    $failed = @()
    foreach ($job in $jobs) {
        $job.Process.WaitForExit()
        "--- $($job.Name)"
        Get-Content $job.Output, "$($job.Output).err"
        if ($job.Process.ExitCode) { $failed += $job.Name }
    }
    if ($failed) { throw "Failed: $($failed -join ', ')" }
}

# Failures are exceptions. Otherwise GitHub takes the last exit code of curl, which may have had to fail, for that of this script.
exit 0
