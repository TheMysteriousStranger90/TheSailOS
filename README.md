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

Tab completes names, Up and Down go through the history, and `help all | more` describes every command.

## Important Note: Version 0.0.4 - Alpha Stage

This is an early alpha release (version 0.0.4) of TheSailOS. As such, it is not feature-complete and may contain bugs, unstable components, and unimplemented features. Use with caution and be aware that data loss or system instability may occur.

## Default Credentials

- **Username:** thesail
- **Password:** thesail

Without a prepared disk the system runs from memory and logs in as `thesail` by itself. `setupdisk` prepares a disk, and the first start from it asks for the name and the password of the administrator: press Enter for the default ones, or type your own.

Everybody can read the default password here. The system reminds you to change it (`passwd`, or Settings), and until then it does not work over the network (FTP, Telnet, status page).

Accounts of version 0.0.4 are taken over; they choose a new password at the first login. The default credentials of version 0.0.4 itself were:

- **Username:** admin
- **Password:** admin

## Contributing

Pull requests are welcome. For major changes, please open an issue first to discuss what you would like to change.

## Author

Bohdan Harabadzhyu (Bogdan Garabagiu)

## License

[MIT](https://choosealicense.com/licenses/mit/)

## YouTube Review
<details>
<summary>Watch Old Video Review</summary>

[![YouTube](https://img.youtube.com/vi/YeAykl1JTRM/maxresdefault.jpg)](https://youtu.be/YeAykl1JTRM)
</details>
