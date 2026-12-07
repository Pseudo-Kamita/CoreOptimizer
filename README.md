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
  - **AMD Mobile Hybrid (Zen + Zen c):** Distinguishes classic `Zen` cores from dense `Zen c` cores via Windows `EfficiencyClass` and AMD `CPUID 0x80000026` fallback (e.g., select Ryzen 7040/8040 & Ryzen AI 300 models — real-hardware feedback welcome).
  - **Standard Homogeneous (Single-Tier) CPUs:** Displays an upfront notice that performance gains may be limited on non-hybrid, single-CCD processors (still usable for basic core pinning / core isolation).
  - **Unclassified / New CPU Fallback:** When core tiers or vendor cannot be reliably classified by the OS, displays total physical cores / logical threads (`C / T`) cleanly like Windows Task Manager.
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

## How It Works & Architecture (Expandable)

> Feel free to skip this section if you only want basic usage. Expand the toggles below to read a beginner-friendly overview, system architecture diagram, CPU detection pipeline, and Win32 API details.

<details>
<summary><strong>1. What Is Core Optimizer & Why Use It? (Plain-Language Guide)</strong></summary>

Modern CPUs rarely treat every core equally — cores inside a single package often differ in performance characteristics, power draw, or cache layout:

- **Intel Hybrid (`P / E / LP-E`)**: Pairs high-throughput **P-Cores** (Performance), energy-efficient **E-Cores** (Efficiency), and ultra-low-power **LP-E Cores** separated on an SoC low-power island to extend laptop idle battery life.
- **AMD Dual-CCD (`CCD 0 / CCD 1`)**: Splits cores across two chiplets (CCDs) on chips like the Ryzen 9 7950X3D and 9950X3D; crossing CCD boundaries incurs inter-chiplet cache latency, or one CCD (`CCD 0`) may carry larger 3D V-Cache.
- **AMD Mobile Hybrid (`Zen + Zen c`)**: Combines classic **Zen** cores with compact, power-dense **Zen c** cores on select mobile Ryzen APUs.

While Windows schedules most workloads automatically, there are times when you explicitly want games, streaming software, heavy builds, or background updaters pinned to a chosen tier. Core Optimizer focuses purely on that task with **zero ads, zero paywalls, and zero background meddling** on unconfigured apps or your Windows power plan.

- **Hard Affinity vs. Soft CPU Sets**:
  - **Hard Affinity (`SetProcessAffinityMask`)**: Strictly restricts threads to your chosen cores — effective on desktops to keep games on `CCD 0` or away from E-cores.
  - **Soft CPU Sets (`SetProcessDefaultCpuSets`)**: Advises Windows to prefer your selected cores while still letting the scheduler spill over or balance idle power states cleanly. **On laptops (such as Core Ultra 258V)** running on battery, **Advanced → Soft CPU Sets** is recommended so idle P-cores can still power-gate normally.

</details>

<details>
<summary><strong>2. System Architecture & Runtime Lifecycle (Diagram)</strong></summary>

Core Optimizer cleanly separates the presentation layer (`CoreOptimizer.App`) from the native OS / topology / scheduling layer (`CoreOptimizer.Core`):

```mermaid
flowchart LR
    UI["CoreOptimizer.App (WPF · MVVM · System Tray)"] -->|Rules and preferences| CORE["CoreOptimizer.Core (Detection · Engine · Services)"]
    CORE -->|Runtime state and metrics| UI
    CORE --> TOPO["CpuTopologyDetector (Win32 CpuSet + CPUID)"]
    CORE --> ENG["RuleEngine (Background polling loop)"]
    CORE --> MON["CpuMonitor & ProcessScanner (CPU · GPU · RAM)"]
    CORE --> CFG["ConfigStore (config.json)"]
    TOPO --> WIN["Windows OS API (kernel32 · ntdll · pdh · Registry)"]
    ENG --> WIN
    MON --> WIN
```

**End-to-End Execution Lifecycle**

1. **Startup & Topology Classification**: `ConfigStore` loads `%LocalAppData%\CoreOptimizer\config.json` (or `config.json` beside `CoreOptimizer.exe` in portable mode), and `CpuTopologyDetector.Detect()` inspects your CPU cores, L3 cache domains, and vendor once at startup.
2. **Background Rule Enforcement (`RuleEngine`)**: Whenever at least one saved rule is enabled, the background loop snapshots running processes at your chosen refresh rate (`500ms / 1000ms / 2000ms`) and applies affinity/CPU Sets, priority, and EcoQoS strictly to matching targets. *(Unconfigured apps and Windows power plans are never modified.)*
3. **Live Monitoring (`MainViewModel`)**: While the main window is visible, a 1-second `DispatcherTimer` updates the grouped process list and `CpuMonitorService` sparklines. Minimizing the window to the **system tray** invokes `PauseUiUpdates()`, pausing UI redraws, GPU counters, and sparkline sampling until restored.
4. **Instant Restoration**: Toggling a rule off or deleting it immediately invokes `RuleEngine.RestoreProcessDefaults()`, returning running instances to the default all-core system mask, default CPU Sets, and default EcoQoS/priority state.

</details>

<details>
<summary><strong>3. How Automatic CPU Topology Detection Works</strong></summary>

Rather than hardcoding CPU model lookup tables, `CpuTopologyDetector` combines Windows kernel topology data with CPU hardware reporting so newer processors work automatically:

1. **Vendor Identification (`CpuVendor`)**: Reads `VendorIdentifier` (`GenuineIntel` / `AuthenticAMD`) from `HKLM\HARDWARE\DESCRIPTION\System\CentralProcessor\0`, falling back to `ProcessorNameString` heuristics if needed.
2. **Win32 CpuSet Enumeration (`GetSystemCpuSetInformation`)**: Collects every logical processor's `Id` (`CpuSetId`), processor `Group`, `LogicalProcessorIndex`, physical `CoreIndex` (for SMT/HT sibling pairing), `LastLevelCacheIndex` (L3 domain), `EfficiencyClass` (performance/efficiency tier), and `AllFlags` (`IsParked`).
3. **Intel Hybrid Classification**:
   - **2-Tier (`P + E`)**: Two `EfficiencyClass` levels sharing the same LLC domain (e.g., i7-13700K `8P (16T) + 8E (8T)`, Core Ultra 285K).
   - **Low-Power Island (`P + LP-E`)**: Two `EfficiencyClass` levels where P-cores share an LLC domain (`llcIsSharedDomain`) and lower-tier cores sit exclusively on a separate LLC (e.g., Lunar Lake `258V` `4P (4T) + 4 LP-E (4T)` and 8-core Panther Lake). The shared-LLC check guards against VMs or firmware that report a unique LLC per core.
   - **3-Tier (`P + E + LP-E`)**: Either 3+ distinct `EfficiencyClass` tiers (`Meteor Lake`), or two `EfficiencyClass` levels where lower-tier cores appear both inside and outside P-core LLC domains (`Panther Lake`).
4. **AMD Dual-CCD & Mobile Hybrid (`Zen + Zen c`) Classification**:
   - **Mobile Hybrid (`Zen + Zen c`)**: When Windows reports multiple `EfficiencyClass` tiers on an AMD CPU, high-class cores map to `Zen` and compact dense cores map to `Zen c` (separate CCX LLC domains are never misclassified as Intel-style `LP-E`). If Windows reports only a single `EfficiencyClass`, `TryEnrichAmdHardwareCoreTypes` uses a dedicated short-lived thread (`1000ms` timeout) with `SetThreadGroupAffinity` per physical core to read **AMD `CPUID Fn8000_0026`** (Core hierarchy level `levelType == 1`, `EBX[31:28]` `CoreType`: `0` = Classic Zen, `1` = Dense Zen c).
   - **Multi-CCD (`MultiCcd`)**: Uniform `EfficiencyClass` and `CoreType`, with 2+ distinct `LastLevelCacheIndex` domains (e.g., `7950X3D` / `9950X3D` split into `CCD 0` and `CCD 1`).
5. **Standard / Unclassified CPU Fallback**: Single-tier CPUs and hybrid chips with `Unknown` vendor fall back cleanly to Task-Manager-style total core/thread counts (`C / T`) instead of guessing tier names.

</details>

<details>
<summary><strong>4. Enforcement Mechanisms, Monitoring & Safety Guards (Win32 API Details)</strong></summary>

| Component | Win32 API / Implementation | Behavior & Safety Design |
| :--- | :--- | :--- |
| **Process Enumeration** | `CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS)`, `Process32FirstW` / `Process32NextW`, `QueryFullProcessImageNameW` | Groups instances by normalized `.exe` name and protects against PID reuse |
| **Hard Affinity** | `GetProcessAffinityMask`, `SetProcessAffinityMask`, `SetProcessDefaultCpuSets(null, 0)` | Applies the chosen core bitmask strictly and clears leftover Soft CPU Sets overrides |
| **Soft CPU Sets** | `SetProcessAffinityMask(systemMask)`, `SetProcessDefaultCpuSets` | Restores full process affinity mask first, then passes preferred `CpuSetId` values to the OS scheduler |
| **Priority / EcoQoS** | `GetPriorityClass` / `SetPriorityClass`, `SetProcessInformation(ProcessPowerThrottling)` | Only modifies priority class or EcoQoS (`PROCESS_POWER_THROTTLING_EXECUTION_SPEED`) when explicitly configured |
| **Live CPU & Parked Monitor** | `ntdll.dll` `NtQuerySystemInformation(SystemProcessorPerformanceInformation = 8)` + `GetSystemCpuSetInformation` | Computes per-thread utilization from `IdleTime` / `KernelTime` / `UserTime` deltas, refreshes `IsParked` every 3 ticks, keeps `30s / 45s / 60s` ring queues |
| **GPU & Memory Metrics** | `pdh.dll` `PdhAddEnglishCounterW(\GPU Engine(*)\Utilization Percentage)`, `K32GetProcessMemoryInfo` | Uses locale-independent English PDH counters (graceful `0%` fallback if unavailable); freezes list row positions on hover/dropdown open |
| **Safety & Protection** | `ProcessProtectionList`, `_pidStates` outcome cache | Never touches critical OS processes (`system`, `csrss.exe`, `lsass.exe`, `dwm.exe`); caches `ERROR_ACCESS_DENIED(5)` PIDs to skip repeated calls on anti-cheat processes |
| **Persistence & Autostart** | `ConfigStore` (`config.json.tmp` atomic replace + `.bak` backup), `AutostartService` | Optional admin autostart registers a battery-friendly UTF-16 LE Task Scheduler job (`CoreOptimizer_AutoStart`, `DisallowStartIfOnBatteries=false`, `StopIfGoingOnBatteries=false`) |

</details>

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

### v1.0.2
- **Fixed Dark Mode Black Text in Programs Tab**: Fixed an issue where program names and metric values (CPU · GPU · Memory) remained black in Dark Mode (`CleanListBoxStyle` and base control theme foreground propagation).
- **Consistent Per-Tier Thread Counts (`nT`)**: Standardized header summaries so every detected tier always displays its logical thread count (e.g., `8P (16T) + 8E (8T)`, `6P (12T) + 8E (8T) + 2 LP-E (2T)`, `4P (4T) + 4 LP-E (4T)`).
- **Improved Intel `P + LP-E` Detection (Lunar Lake 258V, etc.)**: Accurately separates low-power island cores (`4P (4T) + 4 LP-E (4T)`) when no compute E-cores exist, hides the empty `E-Cores Avg` monitor card and duplicate `E-Cores Only` preset (preserving existing `config.json` compatibility), and guards against abnormal per-core LLC reporting.
- **Added AMD Mobile Hybrid (`Zen + Zen c`) Support**: Detects classic `Zen` and dense `Zen c` cores via Windows `EfficiencyClass` and `CPUID 0x80000026` fallback, with dedicated presets, monitor labels, and `-SMT` tags *(verified against hardware/OS specs with synthetic unit tests; real-hardware feedback welcome)*.
- **Task-Manager-Style Fallback for Unknown / Unclassified CPUs**: Displays total physical cores / logical threads (`C / T`) when vendor or tier metadata is unavailable.
- **Expandable Architecture & How-It-Works Guide**: Added collapsible `<details>` toggles to `README.md` / `README.ko.md` explaining the purpose, architecture diagram, topology pipeline, and Win32 APIs.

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
