# Orbis Browser

Orbis is a lightweight, minimalist web browser for Windows. It is built with **WinUI 3** and the **Microsoft Edge WebView2** runtime, and keeps a compact vertical tab column, a floating address capsule, and a page that gets the rest of the window.

Repository: <https://github.com/NightEye2004/Orbis-Browser>

## Table of contents

- [Features](#features)
- [Requirements](#requirements)
- [Installation](#installation)
- [Running without installing](#running-without-installing)
- [Building from source](#building-from-source)
- [Building the installer](#building-the-installer)
- [Troubleshooting](#troubleshooting)
- [Repository structure](#repository-structure)
- [Performance notes](#performance-notes)

## Features

Implemented in this repository:

- Vertical tabs with favicons, loading indicator, mute indicator and per-tab close.
- Spaces (tab groups) with a space switcher.
- Bookmarks, history and a downloads panel with a Save As dialog.
- Private tabs using a separate WebView2 profile.
- Ad/tracker blocking with a local blocklist.
- Auto-translate of pages to English.
- Session restore on launch.
- Light, dark and system themes with a translucent sidebar.
- Keyboard shortcuts: `Ctrl+T`, `Ctrl+W`, `Ctrl+L`, `Ctrl+R`, `Ctrl+H`, `Ctrl+N`, `F11`.

Not implemented: extensions, sync, profiles beyond the default/private split, split view.

## Requirements

| Component | Requirement |
| --- | --- |
| Windows | Windows 10 version 1809 (build 17763) or later |
| Architecture | x64 |
| .NET | .NET 10 Desktop Runtime |
| Windows App Runtime | 2.7 |
| WebView2 | Microsoft Edge WebView2 Runtime (Evergreen) |

The installer checks for the WebView2 Runtime and shows a download link if it is missing.

## Installation

1. Open the [GitHub Releases page](https://github.com/NightEye2004/Orbis-Browser/releases).
2. Download the latest installer: **`Orbis-Setup-1.0.0.exe`**.
3. Run the installer and follow the prompts.
4. Optionally enable the desktop shortcut.
5. Launch **Orbis Browser** from the Start Menu or desktop shortcut.

**Uninstall:** use “Add or remove programs” in Windows Settings and select **Orbis Browser**.

**User data:** profiles, settings, history, bookmarks and the debug log are stored under `%LOCALAPPDATA%\Orbis`. Uninstalling Orbis does **not** delete this folder; remove it manually if you want a clean reset.

## Running without installing

Orbis is **not** a portable application. The published build is framework-dependent and requires the .NET 10 Desktop Runtime, Windows App Runtime 2.7 and the WebView2 Runtime.

If you do not want to install Orbis, you can run the published executable directly after installing those runtimes:

```powershell
Windows\src\Orbis.Windows\publish\framework\Orbis.Windows.exe
```

A self-contained publish (larger, no .NET/Windows App Runtime install required) can be produced with:

```powershell
dotnet publish Windows\src\Orbis.Windows\Orbis.Windows.csproj -c Release -r win-x64 --self-contained true -o Windows\src\Orbis.Windows\publish\self-contained
```

Self-contained output is about 231 MB and still requires the WebView2 Runtime.

## Building from source

### Prerequisites

- [.NET SDK 10.0.100](https://dotnet.microsoft.com/download) or later (`global.json` pins `10.0.100` with `latestFeature`).
- Windows 10 1809+ with the Windows SDK.
- Visual Studio 2022 17.14+ or the .NET CLI.

### Clone and restore

```powershell
git clone https://github.com/NightEye2004/Orbis-Browser.git
cd Orbis-Browser
dotnet restore Windows\src\Orbis.Windows\Orbis.Windows.csproj
```

### Build and run

```powershell
dotnet build Windows\src\Orbis.Windows\Orbis.Windows.csproj -c Debug
Windows\src\Orbis.Windows\bin\Debug\net10.0-windows10.0.19041.0\win-x64\Orbis.Windows.exe
```

Release build:

```powershell
dotnet build Windows\src\Orbis.Windows\Orbis.Windows.csproj -c Release
```

### Publish

Framework-dependent (used by the installer):

```powershell
dotnet publish Windows\src\Orbis.Windows\Orbis.Windows.csproj -c Release -r win-x64 --self-contained false -p:WindowsAppSDKSelfContained=false -o Windows\src\Orbis.Windows\publish\framework
```

The output is approximately 79 MB.

## Building the installer

The installer is an **Inno Setup 6** script at `installer\Orbis.iss`.

1. Publish the framework-dependent build (command above).
2. Install Inno Setup 6.
3. Compile:

```powershell
& "C:\Program Files (x86)\Inno Setup 6\ISCC.exe" installer\Orbis.iss
```

The installer is written to `artifacts\Orbis-Setup-1.0.0.exe`.

Verify the result by running the installer on a clean Windows 10/11 x64 machine, launching Orbis, and uninstalling it. Confirm `%LOCALAPPDATA%\Orbis` remains after uninstall.

> Note: the installer has not been compiled in this repository yet; `ISCC` is not present in the development environment used to prepare this README.

## Troubleshooting

**Installer says WebView2 is missing**
Install the [WebView2 Evergreen Runtime](https://developer.microsoft.com/microsoft-edge/webview2/) and rerun the installer.

**Orbis does not start; .NET or Windows App Runtime errors**
Install the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download) and the [Windows App Runtime 2.7](https://learn.microsoft.com/windows/apps/windows-app-sdk/downloads).

**App starts then exits**
Check `%LOCALAPPDATA%\Orbis\debug.log` for the last error. Delete `%LOCALAPPDATA%\Orbis\WebView2` if the profile is corrupted.

**Build or NuGet restore fails**
Ensure the .NET 10 SDK is selected (`dotnet --version`), then run `dotnet restore` from the repository root. Delete `bin/` and `obj/` if a previous build is locked.

**Installer errors**
Run the installer from an elevated prompt if the install directory is protected, and temporarily disable antivirus if it blocks `ISCC` output.

## Repository structure

| Path | Purpose |
| --- | --- |
| `Windows/src/Orbis.Windows` | WinUI 3 application |
| `Windows/src/Directory.Packages.props` | Central NuGet package versions |
| `Windows/src/global.json` | Pinned .NET SDK |
| `Windows/docs` | Architecture and phase notes |
| `Windows/experimental` | WebView2 hosting proof of concept (not part of the app) |
| `installer/Orbis.iss` | Inno Setup installer script |
| `.github/workflows/release.yml` | GitHub Actions release build |
| `Search/` | Original macOS Search Browser reference (not part of Orbis) |

## Performance notes

Orbis is designed to be lightweight: a small UI, no bundled Chromium, and the Evergreen WebView2 Runtime. Actual memory use depends on the number of open tabs, the websites loaded and the WebView2 processes. In this repository an idle Release build measured roughly 142 MB of working set for the .NET + WebView2 process set; this is not a guarantee and will vary by machine and workload.