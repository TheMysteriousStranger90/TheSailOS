# TheSailOS
[![CI](https://github.com/TheMysteriousStranger90/TheSailOS/actions/workflows/ci.yml/badge.svg?branch=develop)](https://github.com/TheMysteriousStranger90/TheSailOS/actions/workflows/ci.yml)

![Image 1](Images/Screen.png)

## Overview

TheSailOS is an operating system built using C# and the Cosmos (C# Open Source Managed Operating System) framework. This project aims to provide a learning experience in OS development, exploring various aspects such as kernel design, file system management, networking, process management, and user interface.

## How To Download And Install
For details, see the documentation [here](https://themysteriousstranger90.github.io/TheSailOS/installation/).

## Features

- **File System:**
    - Custom virtual file system (VFS)
    - Support for file and directory operations (create, delete, read, write, copy, move, rename)
    - Disk management (format, partition, list partitions)

- **Permissions System:**
    - File ownership tracking
    - Read/Write access control
    - Administrator override capabilities
    - Permission management commands (`permissions`, `setpermissions`)
    - User-based access restrictions

- **Networking:**
    - TCP/IP stack
    - DNS resolution
    - Ping utility
    - TCP and UDP client/server implementations

- **Command-Line Interface (CLI):**
    - Command history
    - Command aliasing
    - Built-in commands for file system, system, network, hardware, and process management

- **User Sessions:**
    - Session management for user authentication and authorization.
    - Login and logout commands.
    - Session tracking and activity monitoring.

- **Process Management:**
    - Ability to run applications and games as separate processes.
    - Memory management for processes.

- **Applications:**
    - Text editor
    - Calculator
    - Simple games (Snake, Tetris, Tic-Tac-Toe)

- **Audio:**
    - Audio playback support

## Build And Run (Development Version)

The kernel on the `develop` branch is a rewrite for [Cosmos gen3](https://cosmosos.github.io/) and .NET 10. Install Cosmos gen3 and the .NET 10 SDK, then run:

```powershell
dotnet test --solution TheSailOS.slnx
cosmos build -p src/TheSailOS.Kernel -a x64
cosmos run -p src/TheSailOS.Kernel -a x64
```

The kernel also builds for ARM64 (`-a arm64`) and runs on the ARM64 machine of QEMU. It has not been tried on a real ARM64 computer such as a Raspberry Pi.

The shell of the new kernel understands pipes, redirections, variables, loops, scripts and background jobs, for example:

```sh
grep -i error system.log | sort | uniq -c > summary.txt
for f in *.txt; do copy $f ~/Documents; done
```

Other examples: `schedule add 'daily 07:30' 'run ~/backup.sail'`, `timer 5m tea is ready`, `ping example.com`, `playaudio song.wav`. Alt+F1 to Alt+F3 switch between consoles. For the network and sound in QEMU, start with `cosmos run -p src/TheSailOS.Kernel -a x64 --audio intel-hda`.

The desktop can also be used from a browser on another computer or a phone: `remote on desktop`, or Settings, Remote access. It needs an installed system, because the live one has no password. In QEMU, add `--hostfwd tcp::8443-:8443` and open `https://localhost:8443`. The system signs its certificate itself, so the browser asks before it opens the page; `remote` shows the fingerprint to compare.

### Scripts and packages

`lua` runs scripts in Lua 5.5, or each line you type. Besides the language there are `io`, `os`, `json` and `sail`:

```lua
local text, code = sail.run('ls | wc -l')        -- a command of the shell
local answer = sail.fetch('https://example.com') -- status, headers, body
sail.notify('Done') sail.beep(440, 200) sail.sleep(0.5)
for _, file in ipairs(sail.list('~')) do print(file.name, file.size) end
```

A package adds a command or an application to your account. It may only do what you allow when you install it, and you can take that back at any time (`package deny`, or the application Packages).

```sh
package new -t game bricks      # a package that works: command, app or game
package install bricks          # asks what it may do; then it is in the menu
package pack bricks             # makes bricks-1.0.sailpkg for others
package remove bricks           # and undo brings it back
```

`package.txt` names what the package wants, one line for each: `allow = read ~/Documents`, `write ~/Notes`, `network example.com`, `run ls`, `notify`, `sound`. An application says with `ui` what is in its window:

```lua
local n = 0
local label = ui.text { text = '0', size = 32, align = 'center' }
ui.show(ui.column { padding = 16,
  label,
  ui.button { text = 'More', click = function() n = n + 1 label.text = n end },
})
```

There are `column`, `row`, `text`, `button`, `input`, `check`, `choice`, `progress`, `canvas`, `space` and `line`, the timers `ui.every(seconds, f)` and `ui.after`, and the questions `ui.alert`, `ui.confirm` and `ui.prompt`. The templates show how they are used.

Tab completes names, Up and Down go through the history, and `help all | more` describes every command.

## Versions

- **1.0.0-alpha.1** is the current version: the kernel on Cosmos gen3 with the desktop. It is an alpha: it may contain bugs, and data loss is possible. Do not give it a disk with something important on it.
- **0.0.4** is the old version for the text console only, on Cosmos gen2. It is not developed any more.

## Memory

Give the computer or the virtual machine at least **512 MB**; `cosmos run` does so by itself. For large screens and many open web pages 1024 MB are better (`cosmos run --memory 1024`).

## Size Of The Screen

- The menu at the start of the computer offers 1920 × 1080, 1600 × 900, 1280 × 720 and 1024 × 768. Without a choice the system starts after 3 seconds in the size the computer prefers.
- On the graphics card of VMware the size can also be changed later, in Settings, Display.
- F11 gives a window the whole screen and takes it back.

## Default Credentials

- **Username:** thesail
- **Password:** thesail

Without a disk of its own the system runs from memory. If the computer has a disk, the first screen offers to set it up: choose it, type its name to confirm that it is erased, and restart. "Go on without a disk" starts the desktop as `thesail`; later the application Disks or the command `setupdisk` does the same. The first start with the disk asks for the name and the password of the administrator: press Enter for the default ones, or type your own.

Everybody can read the default password here. The system reminds you to change it (`passwd`, or Settings), and until then it does not work over the network (FTP, Telnet, status page).

Accounts of version 0.0.4 are taken over; they choose a new password at the first login. The default credentials of version 0.0.4 itself were:

- **Username:** admin
- **Password:** admin

## Contributing

Pull requests are welcome. For major changes, please open an issue first to discuss what you would like to change.

## Author

Bohdan Harabadzhyu (Bogdan Garabagiu), 2025–2026

- Website: https://bohdan-harabadzhyu-homepage.vercel.app/
- GitHub: https://github.com/TheMysteriousStranger90
- Email: bohdan_harabadzhyu@outlook.com

## License

[MIT](https://choosealicense.com/licenses/mit/)

## YouTube Review
<details>
<summary>Watch Old Video Review</summary>

[![YouTube](https://img.youtube.com/vi/YeAykl1JTRM/maxresdefault.jpg)](https://youtu.be/YeAykl1JTRM)
</details>
