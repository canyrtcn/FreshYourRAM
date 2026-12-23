<div align="center">

# FreshYourRAM

**A fast, lightweight, non-disruptive RAM optimizer for Windows 10 & 11.**

Reclaim bloated Windows standby caches and idle working-set memory—without ever closing Chrome, your browser tabs, editors, or active workflows.

[![Platform](https://img.shields.io/badge/Platform-Windows%2010%20%2F%2011%20(x64)-DC1C1C?style=for-the-badge&labelColor=140E0E)](https://github.com/canyrtcn/FreshYourRAM/releases)
[![.NET](https://img.shields.io/badge/.NET-10.0-C81414?style=for-the-badge&logo=dotnet&logoColor=FFFFFF&labelColor=140E0E)](https://dotnet.microsoft.com/download/dotnet/10.0)
[![Release](https://img.shields.io/badge/Release-v1.0.0-DC1C1C?style=for-the-badge&labelColor=140E0E)](https://github.com/canyrtcn/FreshYourRAM/releases/tag/v1.0.0)
[![Footprint](https://img.shields.io/badge/Tray%20RAM-~18%20MB-B81414?style=for-the-badge&labelColor=140E0E)](#why-freshyourram)
[![License](https://img.shields.io/badge/License-MIT-9E1212?style=for-the-badge&labelColor=140E0E)](LICENSE)

<br/>

![FreshYourRAM Preview](docs/preview.png)

</div>

---

## Why FreshYourRAM?

Modern browsers, Electron apps, and Windows' own Standby File Cache can quietly consume gigabytes of RAM over long sessions—leaving games stuttering and apps sluggish even when you aren't actively using everything that's open.

Most RAM cleaners either **kill background apps** (losing your open tabs and unsaved work) or **allocate giant dummy memory blocks** (forcing aggressive disk paging that freezes your PC). **FreshYourRAM** takes the clean, native approach:

- **Zero Process Termination:** Never kills, suspends, or unloads Chrome, VS Code, Discord, or any running application.
- **Uninterrupted Active Work:** Automatically protects your currently focused window and detects fullscreen games, movies, and presentations to pause background cleanup before a single frame drops.
- **Truly Lightweight:** Runs as a native WPF application (~358 KB framework-dependent single-file build), slows background polling when hidden, and compacts its own footprint to **~18 MB RAM** and **~0.0% idle CPU** in the system tray.

---

## Features

| Feature | Details |
| :--- | :--- |
| **Dynamic Thermal Gauge** | Smooth real-time memory ring, live sparkline, and system tray icon that shift continuously from **green** (low) → **yellow** → **orange** → **crimson red** (critical). |
| **Three Cleanup Levels** | Choose **Soft** (gentle cold-page trim + low-priority standby), **Balanced** (+ system file cache & full standby purge), or **Deep** (+ modified page flush & physical page combining). |
| **Active App & Fullscreen Shield** | Skips your focused window and pauses auto-cleaning automatically during fullscreen Direct3D games, videos, or presentations via `SHQueryUserNotificationState`. |
| **Smart Auto-Clean** | Silently frees memory in the background whenever usage exceeds your configurable threshold (`60%–95%`) with a customizable cooldown (`5–30 min`). |
| **Grouped App Inspector** | Groups multi-process apps (like Chrome's 20+ processes) into a single clean row—protect any app permanently with one click or trim its cold RAM without closing it. |
| **Live System Tray** | Dynamic live `%` tray icon, left-click toggle, middle-click instant clean, right-click quick actions, and optional silent startup with Windows (`--minimized`). |
| **Built-in GitHub Updater** | Checks GitHub Releases directly from **Settings**, downloads the matching build, validates PE headers + `SHA256SUMS.txt`, and seamlessly updates in place. |
| **Bilingual UI (EN / TR)** | Defaults to **English** with instant live switching to **Turkish** in Settings. All preferences and exclusion lists are saved locally. |

---

## How It Works Under the Hood

FreshYourRAM calls documented Windows memory management APIs directly via P/Invoke:

- **`EmptyWorkingSet` (`psapi.dll`)** — Gently releases cold, unreferenced working-set pages from non-protected processes while leaving all windows and tabs intact. Works out of the box in **Standard Mode** for user-owned apps.
- **`NtSetSystemInformation` (`ntdll.dll`)** — Purges the Standby List / Low-Priority Standby List, flushes Modified pages cleanly to disk, and invokes physical memory page combining (`MemoryCombineInformationEx`) to deduplicate identical pages across browser processes. *(Requires Administrator privileges.)*
- **`SetSystemFileCacheSize` (`kernel32.dll`)** — Trims bloated Windows system file cache safely. *(Requires Administrator privileges.)*
- **`SHQueryUserNotificationState` (`shell32.dll`)** — Detects fullscreen gaming, video playback, and presentation modes so automatic cleanup never interrupts you.

> **Standard vs. Administrator Mode:** FreshYourRAM launches immediately without forcing a UAC prompt and trims user apps right away. Click the subtle shield icon in the top-right title bar anytime to relaunch with Administrator privileges and unlock Standby List, Modified List, Page Combining, and System Cache cleanup.

---

## Download & Installation

Grab the latest release from [**Releases**](https://github.com/canyrtcn/FreshYourRAM/releases/latest):

1. **`FreshYourRAM-v1.0.0-win-x64.exe`** *(~358 KB — Recommended if you have .NET 10 Desktop Runtime)*
   - Ultra-tiny single executable, no installer required.
2. **`FreshYourRAM-v1.0.0-win-x64-standalone.exe`** *(Self-contained)*
   - Includes the .NET runtime bundled inside a single executable—runs on any Windows 10/11 64-bit PC with zero prerequisites.
3. **`SHA256SUMS.txt`**
   - SHA-256 verification hashes for both release binaries.

No installation required—place the `.exe` anywhere you like and run it. Enable **Start with Windows** in **Settings** to launch silently into the system tray at boot.

---

## Building from Source

### Prerequisites
- Windows 10 / 11 (x64)
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)

### Build, Test & Publish

```powershell
# Run unit & safety tests
dotnet test -c Release

# Publish lightweight single-file executable (~358 KB)
dotnet publish FreshYourRAM/FreshYourRAM.csproj -c Release -r win-x64 --no-self-contained -p:PublishSingleFile=true -p:DebugType=none -p:DebugSymbols=false -o dist

# Or publish a standalone self-contained single-file executable
dotnet publish FreshYourRAM/FreshYourRAM.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -p:DebugSymbols=false -o dist
```

---

## Project Structure

```text
FreshYourRAM/
├── FreshYourRAM/              # WPF application (.NET 10, win-x64)
│   ├── Assets/                # Custom RAM-chip application icon
│   ├── Controls/              # Dynamic RadialGauge, SparklineGraph, ThermalColorHelper
│   ├── Models/                # Snapshots, cleanup modes, settings, process groups
│   ├── Native/                # Win32/NtDll P/Invoke, privileges, Windows 11 DWM chrome
│   ├── Services/              # Memory engine, auto-clean, tray, localization, GitHub updater
│   └── Themes/                # Carbon-black & crimson dark theme resources
├── FreshYourRAM.Tests/        # xUnit tests (safety rules, settings, updater, thermal ramp)
├── docs/                      # README showcase artwork
└── LICENSE                    # MIT License
```

---

## License

Released under the [MIT License](LICENSE). Created by [@canyrtcn](https://github.com/canyrtcn).
