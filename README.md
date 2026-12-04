# Core Optimizer by Wook

[한국어 문서 (README.ko.md)](README.ko.md)

> [!WARNING]
> **Development Notice & User Responsibility**  
> This application is currently **under development**. Behavior and features may change without prior notice. Please carefully review all program details and notices before using it, and note that **you assume full responsibility for any results from using this software**.

**Core Optimizer** is a lightweight open-source utility for Intel Hybrid (P+E) and AMD Dual-CCD CPUs that lets you easily pin chosen programs to specific cores and preserve rules across restarts. It also supports live per-core utilization graphs and fine-grained per-process core, priority, and EcoQoS controls — as a single portable executable with **zero ads, zero paywall popups, and zero telemetry**.

---

## Features

- **Strict Opt-In Enforcement**: Core rules are applied strictly to programs you explicitly **Save**. Unconfigured background apps and your Windows power plan are **never** altered.
- **Automatic CPU Topology Detection**: Automatically detects your CPU architecture via the Windows `GetSystemCpuSetInformation` API.
  - **Intel Hybrid (P+E / LP-E):** Supported on both desktops and laptops (e.g., i7-13700K, Core Ultra 285K, 270K Plus, Lunar Lake / Meteor Lake / Arrow Lake / Panther Lake).
  - **AMD Dual-CCD (CCD 0 / CCD 1):** Supported on both desktops and laptops (e.g., Ryzen 9 7950X3D / 9950X3D and other models that benefit from CCD 0 / CCD 1 separation).
  - **Standard Homogeneous (Single-Tier) CPUs:** Displays an upfront notice that performance gains may be limited on non-hybrid, single-CCD processors (still usable for basic core pinning / core isolation).
- **Two-Pane Workflow & Advanced Controls**:
  1. In **Running Programs (Unconfigured)**, pick a quick preset (`P-Cores Only`, `P-Cores Physical (No-HT)`, `E-Cores Only`, `Low-Power E-Cores Only`, `CCD 0 Only`, etc.) or click **Advanced** to toggle individual logical cores.
  2. Click **Advanced** optionally to configure **Hard Affinity** vs **Soft CPU Sets**, **CPU Priority**, and **Efficiency Mode (EcoQoS)**.
  3. Click **Save** — the app moves to **Saved Programs**, enforces rules immediately, and automatically persists across Windows restarts.
- **Live CPU Monitor**: Displays real-time overall and per-thread sparkline graphs with active/parked core state and a configurable **30s / 45s / 60s** history window (graph history resets cleanly when changed).
- **Stabilized Process List**: Sort running processes by **Name (A–Z)**, **Memory**, **CPU Usage**, or **GPU Usage**, filter with live search, and keep row positions frozen while hovering or opening dropdowns.
- **Flexible Settings**:
  - **Startup**: Optional one-click Windows autostart (standard user or battery-friendly UAC-free Administrator Task Scheduler logon job) and minimize-to-tray on close.
  - **Refresh Rate**: Choose **Fast (500ms)**, **Recommended (1000ms)**, or **Power Saving (2000ms)**.
  - **Appearance & Scale**: Follow **System Default**, or switch directly to **Light Mode** / **Dark Mode**; adjust text size live from **80%–120%** using embedded `NanumSquare_ac` fonts.
  - **Language & Admin Controls**: Switch live between **Korean (`한국어`)** and **English**, toggle elevation from the header (**Run as Admin** / **Drop Admin**), and export/import rules via `.json`.
- **Single-File Portable Distribution**: Compiles to one self-contained `CoreOptimizer.exe` with no installer required.

---

## Usage

1. Download `CoreOptimizer.exe` from [Releases](../../releases) (or build from source below).
2. Double-click `CoreOptimizer.exe`.
3. In **Running Programs (Unconfigured)**, select a core preset (or open **Advanced** for individual cores and priority/EcoQoS options) and click **Save**.
4. Saved entries move to **Saved Programs** and remain applied whenever those programs launch — including after system restarts.
5. Open **Settings** to customize **Start automatically with Windows**, **Appearance Theme**, **Text Size (UI Scale)**, **Refresh Rate**, and **CPU Graph Time Window (30s / 45s / 60s)**.

### Portable Mode
By default, settings and rules are stored at `%LocalAppData%\CoreOptimizer\config.json`.  
If you place a `config.json` file in the same folder as `CoreOptimizer.exe`, Core Optimizer runs in portable mode using that file.

### Important Note: Kernel-Level Anti-Cheat Games
Games protected by kernel-level anti-cheat drivers (e.g., Riot Vanguard, Easy Anti-Cheat, BattlEye) block `OpenProcess` / `SetProcessAffinityMask` calls from user-mode utilities (`ACCESS_DENIED`). For protected apps, Core Optimizer safely displays `Needs Admin` and skips repeated calls.

---

## Building From Source

### Requirements
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) on Windows 10/11 (x64)

### Customizing UI Text & Developer Links
- UI copy (Korean / English): [`src/CoreOptimizer.App/Resources/Strings.ko.xaml`](src/CoreOptimizer.App/Resources/Strings.ko.xaml) and [`src/CoreOptimizer.App/Resources/Strings.en.xaml`](src/CoreOptimizer.App/Resources/Strings.en.xaml) (keep matching `x:Key` names in both dictionaries).
- Developer links & metadata: [`src/CoreOptimizer.App/DeveloperInfo.cs`](src/CoreOptimizer.App/DeveloperInfo.cs).

### Run Tests & Build Single-File Executable
```powershell
dotnet test CoreOptimizer.sln -c Release
.\build-release.ps1
```
Output is written to `dist\CoreOptimizer.exe` along with `dist\CoreOptimizer.exe.sha256`.

---

## Changelog

### v1.0.1
- **UI Polish**: Centered the checkbox checkmark geometry so it sits symmetrically inside each checkbox.
- **Cleaner Navigation Bar**: Removed the standalone `Developer` tab from the navigation strip and made the header `by Wook` badge clickable to open Developer Info directly.
- **Intel 3-Tier Hybrid (Panther Lake / Meteor Lake) Detection**: Separated Compute E-cores and SoC-tile LP-E cores using Last-Level Cache (LLC) sharing even when Windows 11 reports identical `EfficiencyClass` values, and tracked E-Core and LP-E averages independently in CPU Monitor.
- **AMD Dual-CCD Support Enhancements**: Added `CCD 0 Avg` / `CCD 1 Avg` KPI cards and dual comparison sparkline graphs in CPU Monitor, separated `CCD 0` / `CCD 1` core groups in Advanced settings, and keyed parked-core lookups safely across processor groups.

### v1.0.0
- Initial public release: Automatic Intel Hybrid (P+E) and AMD Dual-CCD detection, two-pane per-app core management, live CPU Monitor, Korean/English localization, Light/Dark themes, and single-file portable distribution.

---

## License
- Licensed under the [MIT License](LICENSE).
- Embedded font notices are listed in [`THIRD-PARTY-NOTICES.txt`](THIRD-PARTY-NOTICES.txt).
