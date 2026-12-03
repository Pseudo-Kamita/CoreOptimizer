# Core Optimizer by Wook

[한국어 문서 (README.ko.md)](README.ko.md)

**Core Optimizer** is a lightweight, ad-free, single-file Windows utility created by **Wook** for pinning applications to specific CPU cores on hybrid and multi-CCD processors — with **zero paywall popups, zero telemetry, and strict opt-in behavior**.

---

## Features

- **Zero nagging popups**: Free and open source under the MIT License.
- **Strictly opt-in**: Only programs you explicitly save are touched. Unconfigured apps and your Windows power plan are **never** altered behind your back.
- **Universal CPU Topology Detection**: Uses Windows `GetSystemCpuSetInformation` to automatically recognize:
  - **Intel Hybrid (P+E)** desktops & laptops: e.g., i7-13700K, i9-13900K, Core Ultra (Lunar Lake / Meteor Lake / Arrow Lake)
  - **AMD Multi-CCD**: e.g., Ryzen 9 7950X3D / 9950X3D (CCD 0 / CCD 1)
  - **Standard Homogeneous CPUs**: Notifies the user upfront that performance gains are limited on non-hybrid, single-CCD processors.
- **Two-Pane Workflow**:
  1. Pick a preset (`P-Cores Only`, `P-Cores Physical (No-HT)`, `E-Cores Only`, etc.) or click **Advanced** to toggle individual logical cores.
  2. Click **Save** — the app immediately moves into **Saved Programs**, enforces the rule on running processes, and remembers it across PC restarts.
- **Optional Autostart**: Enable or disable Windows startup in one click. Supports both standard-user startup and battery-friendly UAC-free Administrator startup via Task Scheduler.
- **Native Light, Dark & System Theme**: Automatically matches your Windows 11/10 theme or lets you pick Light/Dark manually.
- **Bilingual UI & Adjustable Typography**: Switch seamlessly between **Korean (`한국어`)** and **English** at any time without restarting, with embedded `NanumSquare_ac` fonts and a real-time **80%–120%** text/UI scale slider.
- **Stable Process List & Configurable Graphs**: Smoothly stabilized running process list with sorting by Name, Memory, CPU, or GPU usage, plus configurable **30s / 45s / 60s** real-time CPU Monitor sparkline graphs.
- **Developer Info Tab**: Displays developer contact & repository links (`DeveloperInfo.cs`).
- **Single-File Portable Distribution**: Compiles to a single self-contained `CoreOptimizer.exe` with no installer required.

---

## Usage

1. Download `CoreOptimizer.exe` from [Releases](../../releases) (or build from source below).
2. Double-click `CoreOptimizer.exe`.
3. In **Running Programs (Unconfigured)**, pick a core preset (or click **Advanced** for individual core checkboxes) and click **Save**.
4. The program moves to **Saved Programs** and is automatically managed whenever it launches — including after reboots.
5. (Optional) Open **Settings** to enable **Start automatically with Windows**.

### Portable Mode
By default, configuration is stored at `%LocalAppData%\CoreOptimizer\config.json`.  
If you place a `config.json` file next to `CoreOptimizer.exe`, Core Optimizer runs in portable mode using that local file.

### Note on Kernel Anti-Cheat Games
Games protected by kernel-level anti-cheat drivers (e.g., Riot Vanguard, Easy Anti-Cheat, BattlEye) block `OpenProcess` / `SetProcessAffinityMask` from all user-mode utilities (`ACCESS_DENIED`). For protected apps, Core Optimizer shows a `Needs Admin` status indicator and skips repeated calls safely.

---

## Building From Source

### Requirements
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) on Windows 10/11 (x64)

### Customize Developer Contact Info (Optional)
Edit [`src/CoreOptimizer.App/DeveloperInfo.cs`](src/CoreOptimizer.App/DeveloperInfo.cs) to set your GitHub URL, email, and website before building.

### Run Tests & Build Single-File Executable
```powershell
dotnet test CoreOptimizer.sln -c Release
.\build-release.ps1
```
Output is placed in `dist\CoreOptimizer.exe` along with `dist\CoreOptimizer.exe.sha256`.
