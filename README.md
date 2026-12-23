# FreshYourRAM

A fast, lightweight, non-disruptive RAM optimizer for Windows 10 and Windows 11.

FreshYourRAM reclaims unused working-set pages and bloated Windows memory caches using native Windows memory management APIs—without ever closing your running applications, browsers, or open tabs.

## Features

- **Zero Disruption:** Never terminates or suspends running processes. Open browser tabs, editors, and active sessions remain untouched.
- **Active App & Fullscreen Protection:** Automatically skips the currently focused window and pauses background auto-cleaning during fullscreen games, videos, or presentations (`SHQueryUserNotificationState`).
- **Three Cleanup Levels:**
  - **Soft:** Trims cold process working-set pages and purges low-priority standby cache gently.
  - **Balanced:** Trims working sets, flushes system file cache, and clears the standby list.
  - **Deep:** Flushes modified pages to disk, deduplicates identical physical pages (page combining), and clears caches for maximum headroom.
- **Grouped App Inspector & Protection List:** Groups multi-process apps (e.g., Chrome, VS Code, Discord) into a single row so you can protect any app permanently or trim its unused RAM individually.
- **Lightweight System Tray Mode:** Displays a live RAM percentage icon in the notification area, slows background polling while hidden, and compacts its own memory footprint (~18 MB in tray).
- **Bilingual UI (EN / TR):** Defaults to English with instant live switching to Turkish in Settings; all preferences are saved locally.
- **Optional Startup Integration:** Can launch minimized directly to the system tray when Windows boots.

## How It Works

FreshYourRAM relies exclusively on standard Windows memory management APIs rather than allocating dummy memory or killing processes:

- `EmptyWorkingSet` (`psapi.dll`) — trims unreferenced pages from non-protected processes (works in Standard mode for user-owned apps).
- `NtSetSystemInformation` (`ntdll.dll`) — purges the Standby List / Low-Priority Standby List, flushes the Modified Page List, and runs physical memory page combining (requires Administrator privileges).
- `SetSystemFileCacheSize` (`kernel32.dll`) — trims the Windows system file cache (requires Administrator privileges).

Running in Standard mode works out of the box for trimming user applications. Clicking the shield icon in the title bar restarts FreshYourRAM elevated to unlock kernel-level Standby List and System Cache cleanup.

## Requirements

- Windows 10 / Windows 11 (64-bit)
- [.NET 10 SDK](https://dotnet.microsoft.com/download) (to build from source) or .NET 10 Desktop Runtime (to run the framework-dependent single-file build)

## Building from Source

```powershell
# Run tests
dotnet test -c Release

# Publish a compact single-file executable
dotnet publish FreshYourRAM/FreshYourRAM.csproj -c Release -r win-x64 --no-self-contained -p:PublishSingleFile=true -p:DebugType=none -p:DebugSymbols=false -o dist
```

## License

This project is licensed under the [MIT License](LICENSE).
