# WinAbove

A lightweight, standalone always-on-top utility for Windows. No PowerToys or other third-party frameworks required.

中文: [README.md](README.md)

## Features

- Global shortcut `Win + Shift + A` to pin or unpin the active window
- Tray-based screen picker: right-click the tray icon, then click a window
- Colored border around pinned windows, with customizable color, opacity, and thickness
- Optional title-bar menu, game mode, sound feedback, and start on login
- Closing the settings window hides the app to the tray; use the tray menu to exit

## Usage

Download `WinAbove-1.1.2-win-x64.exe` and run it. On first launch it extracts itself to `%LOCALAPPDATA%\WinAbove\app`; no runtime installation is needed.

- Left-click the tray icon: open settings
- Right-click the tray icon: pick a window, unpin all, open settings, or exit
- Fullscreen games, UAC windows, and the taskbar are not supported

## Tech stack

C# 14 / .NET 10 / WinUI 3 / Windows App SDK 2.6.4. Source supports x86, x64, and ARM64; the published build is x64.

## Build

```powershell
dotnet build WinAbove.slnx -p:Platform=x64
dotnet publish WinAbove/WinAbove.csproj -c Release -p:PublishProfile=win-x64-portable
```

Compress the contents of `WinAbove/AppPackages/portable-x64/` into `WinAbove.Launcher/payload.zip`, then build the single-file executable:

```powershell
cd WinAbove.Launcher
go build -ldflags "-H=windowsgui -s -w" -o WinAbove.exe .
```

The launcher is written in Go and only extracts and starts the app; it is about 32 MB.

## Version and license

Current version: `1.1.2`. See [CHANGELOG.md](CHANGELOG.md) for release notes.

Licensed under the MIT License. See [LICENSE.txt](LICENSE.txt).
