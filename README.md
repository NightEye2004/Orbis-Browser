# Orbis Browser

**A lightweight, minimalist web browser for Windows.**

Orbis is built with WinUI 3 and Microsoft Edge WebView2. It features a compact vertical tab column, a floating address capsule, and a clean browsing interface designed to keep distractions and overhead to a minimum.

**Repository:** [NightEye2004/Orbis-Browser](https://github.com/NightEye2004/Orbis-Browser)

## Download

Visit the [GitHub Releases](https://github.com/NightEye2004/Orbis-Browser/releases) page to download the latest Windows installer.

- **Installer:** `Orbis-Setup-1.0.0.exe`
- **Platform:** Windows 10/11 (x64)

## Table of Contents

- [Features](#features)
- [Requirements](#requirements)
- [Installation](#installation)
- [Running Without Installing](#running-without-installing)
- [Building from Source](#building-from-source)
- [Building the Installer](#building-the-installer)
- [Troubleshooting](#troubleshooting)
- [Repository Structure](#repository-structure)
- [Performance Notes](#performance-notes)

## Features

Implemented features:

- **Vertical Tabs** – Favicons, loading indicators, mute indicators, and individual tab controls.
- **Spaces** – Organize tabs into separate groups with a space switcher.
- **Bookmarks and History** – Save bookmarks and revisit previously viewed pages.
- **Downloads** – Manage downloads through a dedicated panel with a Save As dialog.
- **Private Browsing** – Private tabs use a separate WebView2 profile.
- **Ad and Tracker Blocking** – Local blocklist-based filtering.
- **Auto-Translate** – Translate webpages into English.
- **Session Restore** – Restore your previous browsing session on launch.
- **Themes** – Light, dark, and system themes with a translucent sidebar.
- **Keyboard Shortcuts**:
  - `Ctrl + T` – New tab
  - `Ctrl + W` – Close tab
  - `Ctrl + L` – Focus address bar
  - `Ctrl + R` – Reload page
  - `Ctrl + H` – Open history
  - `Ctrl + N` – New window
  - `F11` – Toggle fullscreen

### Not Yet Implemented

The following features are not currently available:

- Browser extensions
- Cross-device synchronization
- Multiple independent browser profiles
- Split-view browsing

## Requirements

| Component | Requirement |
|---|---|
| Operating System | Windows 10 version 1809 (build 17763) or later |
| Architecture | x64 |
| .NET | .NET 10 Desktop Runtime |
| Windows App Runtime | 2.7 |
| Browser Runtime | Microsoft Edge WebView2 Evergreen Runtime |

The installer checks for the WebView2 Runtime and provides a download link if it is missing.

## Installation

1. Open the [Orbis GitHub Releases](https://github.com/NightEye2004/Orbis-Browser/releases) page.
2. Download `Orbis-Setup-1.0.0.exe` from the latest release.
3. Run the installer.
4. Follow the installation instructions.
5. Optionally enable the desktop shortcut.
6. Launch **Orbis Browser** from the Start Menu or desktop.

### Uninstallation

1. Open Windows Settings.
2. Navigate to **Apps → Installed Apps**.
3. Find **Orbis Browser**.
4. Select Uninstall.

**User data is preserved.** Uninstalling Orbis does not remove its browser profiles or settings.

User data is stored in:

```text
%LOCALAPPDATA%\Orbis
```

This includes profiles, settings, history, bookmarks, and debug logs. Delete this folder manually if you want to completely reset Orbis.

## Running Without Installing

Orbis is not currently a portable application.

The framework-dependent published build requires:

- .NET 10 Desktop Runtime
- Windows App Runtime 2.7
- Microsoft Edge WebView2 Runtime

After installing the required runtimes, you can launch the published executable directly:

```text
Windows\src\Orbis.Windows\publish\framework\Orbis.Windows.exe
```

Alternatively, a self-contained build can be generated:

```powershell
dotnet publish Windows\src\Orbis.Windows\Orbis.Windows.csproj -c Release -r win-x64 --self-contained true -o Windows\src\Orbis.Windows\publish\self-contained
```

The self-contained output is approximately 231 MB and still requires the WebView2 Runtime.

## Building from Source

### Prerequisites

- .NET SDK 10.0.100 or later.
- Windows 10 version 1809 or later.
- Windows SDK.
- Visual Studio 2022 17.14+ or the .NET CLI.

The repository includes a `global.json` file that pins the SDK to version 10.0.100 with `latestFeature` roll-forward.

### 1. Clone the Repository

```powershell
git clone https://github.com/NightEye2004/Orbis-Browser.git
cd Orbis-Browser
```

### 2. Restore Dependencies

```powershell
dotnet restore Windows\src\Orbis.Windows\Orbis.Windows.csproj
```

### 3. Build

Debug configuration:

```powershell
dotnet build Windows\src\Orbis.Windows\Orbis.Windows.csproj -c Debug
```

Release configuration:

```powershell
dotnet build Windows\src\Orbis.Windows\Orbis.Windows.csproj -c Release
```

### 4. Run the Application

The Debug executable is generated at:

```text
Windows\src\Orbis.Windows\bin\Debug\net10.0-windows10.0.19041.0\win-x64\Orbis.Windows.exe
```

You can launch it directly after a successful build.

### 5. Publish

To generate the framework-dependent Release build used by the installer:

```powershell
dotnet publish Windows\src\Orbis.Windows\Orbis.Windows.csproj -c Release -r win-x64 --self-contained false -p:WindowsAppSDKSelfContained=false -o Windows\src\Orbis.Windows\publish\framework
```

The published output is approximately 79 MB.

## Building the Installer

Orbis uses **Inno Setup 6** to generate its Windows installer.

### Prerequisites

- A successful framework-dependent Release publish.
- Inno Setup 6 installed on your system.

Installer configuration:

```text
installer\Orbis.iss
```

### Compile the Installer

After publishing the application, run:

```powershell
& "C:\Program Files (x86)\Inno Setup 6\ISCC.exe" installer\Orbis.iss
```

The installer is generated at:

```text
artifacts\Orbis-Setup-1.0.0.exe
```

### Installation Testing

Before distributing a release, verify the installer on a clean Windows 10/11 x64 environment.

Test the following:

- Installation completes successfully.
- Orbis launches correctly.
- WebView2 initializes.
- Browser navigation works.
- Uninstallation completes successfully.
- `%LOCALAPPDATA%\Orbis` remains intact after uninstalling.

**Note:** The installer has not yet been compiled in the development environment used to prepare this documentation because Inno Setup's compiler (`ISCC.exe`) was unavailable.

## Troubleshooting

| Problem | Suggested Solution |
|---|---|
| WebView2 Runtime is missing | Install the Microsoft Edge WebView2 Evergreen Runtime and restart Orbis. |
| .NET or Windows App Runtime errors | Install the required .NET 10 Desktop Runtime and Windows App Runtime 2.7. |
| Application starts and immediately exits | Check `%LOCALAPPDATA%\Orbis\debug.log` for errors. |
| Browser profile appears corrupted | Back up your data first, then investigate the `%LOCALAPPDATA%\Orbis\WebView2` directory. |
| NuGet restore fails | Verify your .NET SDK version with `dotnet --version`, then run `dotnet restore` again. |
| Build fails due to locked files | Close running instances and retry the build. |

## Repository Structure

| Path | Description |
|---|---|
| `Windows/src/Orbis.Windows/` | Main WinUI 3 application. |
| `Windows/src/Directory.Packages.props` | Centralized NuGet package versions. |
| `Windows/src/global.json` | .NET SDK version configuration. |
| `Windows/docs/` | Architecture documentation and development notes. |
| `Windows/experimental/` | Experimental WebView2 hosting proof of concept. |
| `installer/Orbis.iss` | Inno Setup installer configuration. |
| `.github/workflows/release.yml` | GitHub Actions release workflow. |
| `Search/` | Original macOS Search Browser reference project. |

## Performance Notes

Orbis is designed to minimize unnecessary overhead through a lightweight WinUI interface and the use of the existing Microsoft Edge WebView2 Runtime instead of bundling a separate Chromium installation.

An idle Release build measured approximately **48 MB of working set** across the .NET and WebView2 process set in the development environment.

Actual memory consumption varies depending on:

- Number of open tabs.
- Websites and web applications being loaded.
- WebView2 subprocesses.
- Browser activity and background tasks.
- Available system resources.

The reported measurement is an observation, not a guaranteed memory limit.

---

**Orbis Browser** – Minimal by design. Lightweight by nature.