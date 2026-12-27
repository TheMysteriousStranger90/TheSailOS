# TheSailOS
[![CI](https://github.com/TheMysteriousStranger90/TheSailOS/actions/workflows/ci.yml/badge.svg?branch=develop)](https://github.com/TheMysteriousStranger90/TheSailOS/actions/workflows/ci.yml)

![The desktop](Images/Desktop.png)

An operating system written in C#. The kernel stands on [Cosmos gen3](https://cosmosos.github.io/) and .NET 10, the desktop on Avalonia. There is no other system below it. It is a hobby and a learning project.

## How To Install

Start a computer or a virtual machine from the ISO. The setup appears by itself: choose a disk, type its name, wait, restart. Without a disk the system runs from memory.

**The installation erases the whole disk.** In VMware choose **UEFI**, a **SATA** drive for the disc, and **Bridged** for the network (NAT works too if the services of VMware for it are running). The system finds its address and the time by itself. [Everything else about the installation](https://themysteriousstranger90.github.io/TheSailOS/installation/)

## Features

- **Desktop:** windows, virtual desktops, search, notifications, themes, three languages (English, Russian, Italian)
- **Applications:** files, terminal, editor, browser, spreadsheet, paint, player, notes, calendar, clocks, games and more
- **Time machine:** every change of a file or a setting can be taken back
- **Users:** Argon2id passwords, permissions as in Unix, an event log
- **Shell:** pipes, scripts, jobs in the background, 120 commands
- **Network:** HTTPS, a browser with JavaScript, FTP, Telnet, and the desktop in the browser of another computer
- **Packages:** applications in Lua that may only do what you allow
- **Installer:** starts with UEFI and BIOS, updates keep the version before

| | |
| --- | --- |
| ![The setup](Images/Setup.png) The first start | ![The time machine](Images/TimeMachine.png) The time machine compares a file with an earlier one |
| ![Browser](Images/Browser.png) The browser | ![Day theme](Images/DayTheme.png) The day theme, in Italian |
| ![Settings](Images/Settings.png) Settings | ![Choosing a file](Images/FilePicker.png) Choosing a picture for the wallpaper |
| ![The menu](Images/Menu.png) The menu finds applications and actions | ![About](Images/About.png) About TheSailOS |
| ![A package](Images/Package.png) An application from a Lua package | ![Tetris](Images/Tetris.png) One of the games |
| ![Task manager](Images/TaskManager.png) Task manager | |

These pictures come from an installed system in VMware Workstation.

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

- On an installed system: Settings, Display. On the graphics card of VMware it changes at once, everywhere else at the next start.
- For one start: the menu of the boot loader, which waits 3 seconds.
- F11 gives a window the whole screen and takes it back.

## Default Credentials

- **Username:** thesail
- **Password:** thesail

The first start of an installed system asks for the name and the password of the administrator: press Enter for the default ones, or type your own.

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

The licenses of everything else in the system are in [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt). In the system the command `licenses` shows them.

## YouTube Review
<details>
<summary>Watch Old Video Review</summary>

[![YouTube](https://img.youtube.com/vi/YeAykl1JTRM/maxresdefault.jpg)](https://youtu.be/YeAykl1JTRM)
</details>
