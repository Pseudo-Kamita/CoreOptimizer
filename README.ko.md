# Core Optimizer by Wook (한국어)

[English Documentation (README.md)](README.md)

> [!WARNING]
> **개발 중인 프로그램 안내 사항**  
> 이 프로그램은 현재 **개발 단계**에 있습니다. 기능과 동작 방식은 예고 없이 변경될 수 있으므로, 사용 전 프로그램의 동작 사항과 주의점을 충분히 확인하신 후 사용하시기 바랍니다. **본 프로그램 사용으로 발생하는 모든 결과에 대한 책임은 사용자 본인에게** 있습니다.

**Core Optimizer**는 Intel 하이브리드(P+E) 및 AMD 듀얼 CCD CPU 환경에서 사용자가 지정한 프로그램에만 원하는 코어를 간편하게 할당하고, 재시작 이후에도 설정을 자동으로 유지하는 경량 오픈소스 유틸리티입니다. 실시간 코어별 사용률 모니터링과 프로세스별 세부 코어·우선순위·효율성 모드(EcoQoS) 제어를 지원하며, 광고·유료 결제 알림·텔레메트리 없이 단일 실행 파일(`CoreOptimizer.exe`)로 동작합니다.

---

## 주요 기능

- **철저한 사용자 지정 (Strict Opt-In)**:
  - 사용자가 직접 설정하고 **저장**한 프로그램에만 코어 설정이 적용됩니다.
  - 설정하지 않은 프로그램, 백그라운드 앱, Windows 전원 모드는 **절대** 임의로 건드리지 않습니다.
- **CPU 구조 자동 감지**: Windows `GetSystemCpuSetInformation` API를 통해 CPU 구조를 자동 판별합니다.
  - **Intel 하이브리드 (P+E / LP-E)의 경우 :** 데스크톱 및 노트북 (예: i7-13700K, 285K, 270K Plus, Lunar Lake / Meteor Lake / Arrow Lake / Panther Lake 등) 모두 사용 가능합니다.
  - **AMD 듀얼 CCD (CCD 0 / CCD 1)의 경우 :** 데스크톱 및 노트북 (예: Ryzen 9 7950X3D / 9950X3D — CCD 0 / CCD 1 구분이 필요한 모델) 모두 사용 가능합니다.
  - **AMD 모바일 하이브리드 (Zen + Zen c)의 경우 :** Windows `EfficiencyClass` 및 AMD `CPUID 0x80000026` 기반으로 일반 `Zen` 코어와 고밀도 `Zen c` 코어를 구분 지원합니다. *(일부 Ryzen 7040/8040·Ryzen AI 300 시리즈 등 — 실기 환경 피드백 환영)*
  - **일반 단일구조 범용 CPU의 경우 :** 하이브리드/멀티 CCD 구조가 아닌 CPU에서는 성능 이익이 제한적일 수 있음을 사전 안내합니다.(단순 코어 할당 용도 활용은 가능합니다)
  - **미분류 / 신규 CPU 폴백 :** 세부 계층이나 제조사를 판별하기 어려운 프로세서는 Windows 작업 관리자처럼 전체 물리 코어 / 논리 스레드 수(`C / T`)를 표시합니다.
  - 테스트 완료한 환경 : Core i7 13700K, Core Ultra 258V
- **2단 관리 화면 및 세부 제어**:
  1. **실행 중인 프로그램 (미설정)** 목록에서 프리셋(`P-코어만`, `P-코어 물리만 (No-HT)`, `E-코어만`, `저전력 E-코어만 (LP-E)`, `CCD 0만` 등)을 선택하거나 **고급** 버튼으로 논리 코어를 개별로 선택할 수 있습니다.
  2. **고급** 창에서 코어 적용 방식(**강제 고정 Hard Affinity** / **소프트 선호 CPU Sets**), **CPU 우선순위**, **효율성 모드(EcoQoS)** 를 선택적으로 설정할 수 있습니다.
  3. **저장**을 누르면 즉시 적용되며 아래 **설정 저장된 프로그램** 목록으로 이동해 재부팅 후에도 매번 자동 유지됩니다.
- **실시간 CPU 모니터**: 전체 추이와 논리 코어별 실시간 스파크라인 그래프, 절전(Parked) 상태를 표시하며 **30초 / 45초 / 60초** 표시 구간을 선택할 수 있습니다. (구간 변경 시 그래프 기록은 깔끔하게 초기화됩니다.)
- **안정화된 프로세스 목록**: **이름순 / 메모리 순 / CPU 사용량 순 / GPU 사용량 순** 정렬, 실시간 검색, 마우스 올림·드롭다운 선택 중 목록 위치 고정을 지원합니다.
- **다양한 맞춤 설정**:
  - **시작 및 동작 설정**: 원클릭 자동 시작 켜기/끄기(일반 사용자 또는 노트북 배터리 모드 지원 UAC-free 관리자 작업 스케줄러 등록), 창 닫기 시 트레이 최소화 지원
  - **리프레시 주기**: **빠름 (500ms)** / **권장 (1000ms)** / **절전 (2000ms)** 선택 가능
  - **화면 테마 및 UI 배율**: **시스템 설정 / 라이트 모드 / 다크 모드** 지원, 내장 `NanumSquare_ac` 글꼴 기반 **80%~120%** 실시간 글꼴 크기 조절 슬라이더 제공
  - **언어 및 권한 제어**: 재시작 없는 **한국어 / English** 즉시 전환, 상단 헤더의 **관리자 권한 전환/해제**, `.json` 설정 파일 내보내기·가져오기 지원
- **단일 실행 파일 배포**: 별도 설치 없이 `CoreOptimizer.exe` 파일 하나로 바로 실행 및 공유할 수 있습니다.

---

## 사용 방법

1. [Releases](../../releases)에서 `CoreOptimizer.exe`를 내려받거나 아래 안내대로 직접 빌드합니다.
2. `CoreOptimizer.exe`를 실행합니다.
3. 위쪽 **실행 중인 프로그램 (미설정)** 목록에서 원하는 앱의 코어 옵션을 고른 뒤(필요 시 **고급** 설정 조정) **저장**을 누릅니다.
4. 아래쪽 **설정 저장된 프로그램** 목록으로 이동된 항목은 앞으로 컴퓨터를 재시작하고 해당 앱을 다시 켤 때마다 자동으로 지정 코어가 적용됩니다.
5. **설정** 탭에서 필요에 따라 **Windows 시작 시 자동 실행**, **화면 테마**, **글꼴 크기(80%~120%)**, **리프레시 주기**, **CPU 사용량 추이 표시 구간(30초/45초/60초)** 을 변경할 수 있습니다.

### 포터블 모드
기본적으로 설정 파일은 `%LocalAppData%\CoreOptimizer\config.json`에 저장됩니다.  
`CoreOptimizer.exe`와 같은 폴더에 `config.json` 파일을 두면 해당 파일을 사용하는 포터블 모드로 동작합니다.

### 참고 사항 (커널 레벨 안티치트 게임)
Vanguard, Easy Anti-Cheat, BattlEye 등 커널 레벨 안티치트가 적용된 일부 게임은 Windows 보안 정책상 일반 유저 모드 프로그램의 코어 강제 변경(`SetProcessAffinityMask`)을 차단합니다. 이 경우 `권한 필요` 상태로 안전하게 표시되며 반복 호출을 건너뜁니다.

---

## 작동 원리 및 내부 구조 (펼쳐서 보기)

> 기본 사용만 원하시면 이 부분은 건너뛰셔도 됩니다. 아래 제목을 클릭하면 프로그램의 목적, 전체 구조, CPU 판별 방식, Win32 API 동작 원리를 자세히 펼쳐볼 수 있습니다.

<details>
<summary><strong>1. 이 프로그램은 무엇이며 왜 쓰나요? (쉽게 이해하기)</strong></summary>

최근 출시되는 CPU는 모든 코어의 성격이 같지 않고, **역할이 다른 코어**가 한 칩 안에 섞여 있거나 두 덩어리로 나뉘어 있는 경우가 많습니다.

- **Intel 하이브리드 (`P / E / LP-E`)**: 빠르게 무거운 일을 처리하는 **P-코어(Performance)**, 전력 효율과 멀티태스킹을 맡는 **E-코어(Efficiency)**, 그리고 노트북 유휴 전력 절감을 위해 분리된 **LP-E 코어(Low Power Island)** 로 나뉩니다.
- **AMD 듀얼 CCD (`CCD 0 / CCD 1`)**: Ryzen 9 7950X3D · 9950X3D처럼 코어가 두 개의 CCD(칩렛)에 나뉘어 있을 때, 서로 다른 CCD 간 캐시 통신 지연이나 3D V-Cache 탑재 CCD(`CCD 0`) 편중 여부에 따라 성능 차이가 날 수 있습니다.
- **AMD 모바일 하이브리드 (`Zen + Zen c`)**: 일부 노트북용 Ryzen 칩은 고클럭 **Zen** 코어와 고밀도 절전형 **Zen c** 코어를 조합합니다.

Windows 스케줄러가 대부분의 상황에서 알아서 배치를 해 주지만, 게임·방송·렌더링·백그라운드 앱 등을 **사용자가 원하는 코어 군에만 명확히 배치**하고 싶을 때가 있습니다. Core Optimizer는 바로 이 작업을 **유료 알림이나 광고 없이**, 그리고 **내가 지정·저장한 앱만** 건드리는 가장 단순하고 투명한 방식으로 처리합니다.

- **강제 고정(Hard Affinity) vs 소프트 선호(Soft CPU Sets)**:
  - **강제 고정 (`SetProcessAffinityMask`)**: 지정한 코어 외에는 절대 실행되지 않도록 엄격히 제한합니다. 데스크톱에서 특정 게임의 CCD 고정이나 E-코어 회피에 효과적입니다.
  - **소프트 선호 (`SetProcessDefaultCpuSets`)**: 지정한 코어를 최우선으로 사용하되, 시스템 부하가 급증하면 Windows 스케줄러가 유연하게 다른 코어도 활용할 수 있게 열어 둡니다. **노트북(예: Core Ultra 258V)** 배터리 사용 시 P-코어 깊은 절전 진입을 방해하지 않으려면 **고급 → 소프트 선호(CPU Sets)** 활용을 권장합니다.

</details>

<details>
<summary><strong>2. 전체 아키텍처 및 실행 흐름 (다이어그램)</strong></summary>

Core Optimizer는 UI 계층(`CoreOptimizer.App`)과 OS 제어·감지 계층(`CoreOptimizer.Core`)이 분리되어 있습니다.

```mermaid
flowchart LR
    UI["CoreOptimizer.App (WPF · MVVM · 시스템 트레이)"] -->|사용자 규칙 및 설정 전달| CORE["CoreOptimizer.Core (감지 · 엔진 · 서비스)"]
    CORE -->|상태 스냅샷 및 지표 보고| UI
    CORE --> TOPO["CpuTopologyDetector (Win32 CpuSet + CPUID)"]
    CORE --> ENG["RuleEngine (백그라운드 감시 루프)"]
    CORE --> MON["CpuMonitor & ProcessScanner (CPU · GPU · RAM)"]
    CORE --> CFG["ConfigStore (config.json)"]
    TOPO --> WIN["Windows OS API (kernel32 · ntdll · pdh · Registry)"]
    ENG --> WIN
    MON --> WIN
```

**실행부터 적용까지의 단계별 흐름**

1. **초기화 및 CPU 구조 판별**: 앱이 시작되면 `ConfigStore`가 설정(`%LocalAppData%\CoreOptimizer\config.json` 또는 실행 파일 옆 포터블 `config.json`)을 읽고, `CpuTopologyDetector.Detect()`가 현재 CPU의 코어 계층과 L3 캐시 도메인, 제조사를 한 번 판별합니다.
2. **백그라운드 규칙 감시 루프 (`RuleEngine`)**: 사용자가 설정 저장해 둔 활성 규칙이 있을 때만 설정된 리프레시 주기(`500ms / 1000ms / 2000ms`)마다 실행 중인 프로세스 스냅샷을 대조해, 새로 실행되거나 아직 설정이 반영되지 않은 대상 프로세스에만 코어·우선순위·EcoQoS를 적용합니다. *(저장 목록에 없는 앱이나 Windows 전원 모드는 전혀 건드리지 않습니다.)*
3. **UI 실시간 모니터링 (`MainViewModel`)**: 창이 화면에 열려 있을 때만 `DispatcherTimer`(1초 주기)가 동작해 실행 중인 앱 목록과 `CpuMonitorService`의 코어별 스파크라인을 갱신합니다. 창을 닫아 **시스템 트레이로 최소화**하면 `MainWindow`가 `PauseUiUpdates()`를 호출해 UI 스레드 부하와 GPU/그래프 샘플링을 즉시 멈추고, 트레이 아이콘은 활성 규칙 수만 표시한 채 대기합니다.
4. **즉시 원상 복구**: 저장된 규칙을 **사용 해제**하거나 **삭제**하면 `RuleEngine.RestoreProcessDefaults()`가 즉시 실행되어 해당 프로그램의 코어 선호도와 우선순위·EcoQoS 상태를 Windows 기본값으로 되돌립니다.

</details>

<details>
<summary><strong>3. CPU 구조 자동 감지 원리 (Intel · AMD · 폴백)</strong></summary>

`CpuTopologyDetector`는 고정 CPU 모델명 표에 의존하지 않고, Windows 커널과 CPU 하드웨어가 직접 보고하는 정보를 조합해 신형 CPU에서도 동작하도록 설계되어 있습니다.

1. **제조사 판별 (`CpuVendor`)**: 레지스트리 `HKLM\HARDWARE\DESCRIPTION\System\CentralProcessor\0`의 `VendorIdentifier`(`GenuineIntel` / `AuthenticAMD`)를 우선 확인하고, 값이 비어 있으면 `ProcessorNameString` 문자열로 보조 판별합니다.
2. **Win32 커널 토폴로지 수집 (`GetSystemCpuSetInformation`)**: 모든 논리 프로세서의 `Id`(CpuSetId), `Group`, `LogicalProcessorIndex`, 물리 `CoreIndex`(SMT/HT 형제 스레드 판별용), `LastLevelCacheIndex`(L3 캐시 공유 도메인), `EfficiencyClass`(성능/효율 등급), `AllFlags`(`IsParked` 절전 코어 여부)를 조회합니다.
3. **Intel 하이브리드 분류**:
   - `EfficiencyClass`가 2단계이고 모든 E-코어가 P-코어와 동일한 LLC 도메인에 있으면 **2계층 (`P + E`)** (예: i7-13700K `8P (16T) + 8E (8T)`, Core Ultra 285K 등).
   - `EfficiencyClass`가 2단계이더라도 P-코어와 LLC를 공유하는 코어 없이 **별도 LLC 도메인**에만 하위 코어가 존재하고(`Lunar Lake 258V`, 8코어 Panther Lake 등), P-코어들이 실제로 하나의 LLC를 공유하는 구조라면 **저전력 섬 (`P + LP-E`)** 으로 분류해 `4P (4T) + 4LP-E (4T)`처럼 표시하고 빈 E-코어 항목을 숨깁니다. *(가상 머신이나 펌웨어 이상으로 코어마다 LLC 번호가 따로 매겨진 경우에는 `llcIsSharedDomain` 검증으로 오분류를 방지합니다.)*
   - `EfficiencyClass`가 3단계 이상이거나, 동일 `EfficiencyClass` 안에 P-코어 공유 LLC와 분리된 LLC가 함께 존재하면(`Meteor Lake` / `Panther Lake`) **3계층 (`P + E + LP-E`)** 로 분리합니다.
4. **AMD 듀얼 CCD 및 모바일 하이브리드 (`Zen + Zen c`) 분류**:
   - **모바일 하이브리드 (`Zen + Zen c`)**: Windows `EfficiencyClass`가 2단계 이상 보고되면 고성능 티어를 `Zen`, 고밀도 효율 티어를 `Zen c`로 분류합니다. *(AMD는 별도 CCX에 L3 캐시가 분리되어 있어도 저전력 아일랜드(`LP-E`)로 재분류하지 않습니다.)* 만약 Windows가 `EfficiencyClass`를 단일 값으로만 보고하는 환경이라면, 전용 백그라운드 스레드(`1000ms` 타임아웃)에서 물리 코어당 `SetThreadGroupAffinity`를 잠시 이동해 **AMD `CPUID Fn8000_0026`** (Core 레벨 `levelType == 1`의 `EBX[31:28]` `CoreType`: `0` = Classic Zen, `1` = Dense Zen c)을 직접 읽어 보조 판별합니다.
   - **멀티 CCD (`MultiCcd`)**: `EfficiencyClass`와 `CoreType`이 모두 단일 값이지만 서로 다른 `LastLevelCacheIndex` 도메인이 2개 이상 존재하면(`7950X3D` / `9950X3D` 등) `CCD 0`, `CCD 1` 그룹으로 나눕니다.
5. **일반 / 미식별 CPU 폴백**: 위 조건에 해당하지 않거나 제조사를 판별할 수 없는 하이브리드 CPU는 억지 이름 추측 대신 Windows 작업 관리자처럼 전체 `물리 코어 C / 논리 스레드 T`로 표기합니다.

</details>

<details>
<summary><strong>4. 코어 적용 방식, 모니터링 및 안전 설계 (Win32 API 상세)</strong></summary>

| 기능 영역 | 사용 Win32 API / 구현 방식 | 동작 및 안전 설계 |
| :--- | :--- | :--- |
| **프로세스 스캔** | `CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS)`, `Process32FirstW` / `Process32NextW`, `QueryFullProcessImageNameW` | 실행 중인 프로세스를 `.exe` 이름 단위로 묶어 관리하며 PID 재사용을 방지 |
| **강제 고정 (Hard Affinity)** | `GetProcessAffinityMask`, `SetProcessAffinityMask`, `SetProcessDefaultCpuSets(null, 0)` | 선택한 논리 코어 비트마스크만 허용하고 기존 Soft CPU Sets 지정은 해제 |
| **소프트 선호 (Soft CPU Sets)** | `SetProcessAffinityMask(systemMask)`, `SetProcessDefaultCpuSets` | Hard Affinity는 전체 코어로 열어 둔 채 선호 `CpuSetId` 목록을 Windows 스케줄러에 전달 |
| **우선순위 / 효율성 모드** | `GetPriorityClass` / `SetPriorityClass`, `SetProcessInformation(ProcessPowerThrottling)` | 사용자가 지정한 경우에만 우선순위와 EcoQoS(`PROCESS_POWER_THROTTLING_EXECUTION_SPEED`)를 제어 |
| **실시간 CPU / 파킹 모니터** | `ntdll.dll` `NtQuerySystemInformation(SystemProcessorPerformanceInformation = 8)` + `GetSystemCpuSetInformation` | 직전 샘플과의 `IdleTime` / `KernelTime` / `UserTime` 델타로 논리 코어별 사용률 계산, 3틱마다 `IsParked` 갱신, `30s / 45s / 60s` 순환 큐 유지 |
| **GPU / 메모리 측정** | `pdh.dll` `PdhAddEnglishCounterW(\GPU Engine(*)\Utilization Percentage)`, `K32GetProcessMemoryInfo` | OS 언어와 무관한 영문 PDH 카운터 사용(미지원 시 `0%` 폴백), 앱 목록 호버·드롭다운 조작 중 순서 동결 |
| **시스템 보호 및 예외 처리** | `ProcessProtectionList`, PID 상태 캐시(`_pidStates`) | `system`, `csrss.exe`, `lsass.exe`, `dwm.exe` 등 핵심 OS 프로세스 변경 금지, 커널 안티치트 등으로 `ERROR_ACCESS_DENIED(5)` 반환 시 동일 PID 재호출 생략 후 `권한 필요` 표시 |
| **설정 저장 및 자동 시작** | `ConfigStore` (`config.json.tmp` 원자적 교체 + 손상 시 `.bak`), `AutostartService` | 관리자 자동 시작 시 `schtasks` UTF-16 LE XML(`DisallowStartIfOnBatteries=false`, `StopIfGoingOnBatteries=false`)로 노트북 배터리 모드에서도 동작 |

</details>

---

## 소스에서 빌드 및 문구 수정

### 요구 사항
- Windows 10/11 (x64) 환경 및 [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)

### 문구 및 개발자 링크 수정
- UI 문구 (한국어 / 영어): [`src/CoreOptimizer.App/Resources/Strings.ko.xaml`](src/CoreOptimizer.App/Resources/Strings.ko.xaml), [`src/CoreOptimizer.App/Resources/Strings.en.xaml`](src/CoreOptimizer.App/Resources/Strings.en.xaml) *(양쪽 파일의 `x:Key` 이름은 동일하게 유지해야 합니다.)*
- 개발자 GitHub / 이메일 / 웹사이트: [`src/CoreOptimizer.App/DeveloperInfo.cs`](src/CoreOptimizer.App/DeveloperInfo.cs)

### 테스트 실행 및 단일 실행 파일 빌드
```powershell
dotnet test CoreOptimizer.sln -c Release
.\build-release.ps1
```
빌드가 완료되면 `dist\CoreOptimizer.exe` 및 체크섬 파일 `dist\CoreOptimizer.exe.sha256`이 생성됩니다.

---

## 변경 이력 (Changelog)

### v1.0.2
- **다크 모드 가독성 오류 수정**: 다크 모드에서 **프로그램 관리** 탭의 프로그램 이름과 수치(CPU · GPU · 메모리)가 검은색 글씨로 남아 있던 문제를 수정했습니다.
- **상단 CPU 스레드 수 표기 통일**: Hyper-Threading/SMT 지원 여부에 따라 일부만 표시하던 방식을 정리해 모든 계층에 `(nT)`를 통일 표기하도록 개선했습니다. (예: `8P (16T) + 8E (8T)`, `6P (12T) + 8E (8T) + 2LP-E (2T)`, `4P (4T) + 4LP-E (4T)`)
- **Intel `P + LP-E` 구조 감지 개선 (Lunar Lake 258V 등)**: 일반 E-코어 없이 별도 LLC(저전력 아일랜드)에 LP-E 코어만 탑재된 CPU를 `4P (4T) + 4LP-E (4T)`로 정확히 구분하며, 불필요한 빈 `E-코어 평균` 카드와 중복 `E-코어만` 프리셋을 숨겼습니다. *(기존 저장된 규칙 호환성 유지 및 이상 LLC 오탐 방지 로직 적용)*
- **AMD 모바일 하이브리드 (`Zen` + `Zen c`) 지원 추가**: Windows `EfficiencyClass` 및 `CPUID 0x80000026` 폴백으로 일반 `Zen` 코어와 전력 효율용 `Zen c` 코어를 구분하고 전용 프리셋·모니터·`-SMT` 태그를 적용했습니다. *(사양 기반 구현 및 단위 테스트 완료, 실기 피드백 환영)*
- **신규 / 미식별 CPU 작업 관리자 스타일 폴백**: 제조사나 세부 코어 계층을 시스템에서 구분할 수 없는 CPU는 작업 관리자처럼 전체 코어 및 스레드 수(`C / T`)를 표시합니다.
- **README 작동 원리 및 내부 구조 토글 추가**: 초보자와 상세 동작이 궁금한 사용자 모두 필요에 맞게 펼쳐 볼 수 있도록 접이식 설명을 추가했습니다.

### v1.0.1
- **UI 개선**: 체크박스 내부 체크(✓) 표시가 박스 정중앙에 균형 있게 표시되도록 정렬과 도형 비율을 보정했습니다.
- **상단 내비게이션 정리**: 탭 바의 `개발자 정보` 탭을 제거하고, 헤더의 `by Wook` 배지를 클릭해 개발자 정보 화면으로 바로 이동할 수 있도록 변경했습니다.
- **Intel 3계층 하이브리드 (Panther Lake / Meteor Lake) 감지 강화**: Windows 11이 Compute E-코어와 SoC LP-E 코어를 동일한 `EfficiencyClass`로 보고하는 환경에서도 L3 캐시(LLC) 공유 여부를 기준으로 P / E / LP-E 코어를 분리 감지하고, 모니터의 E-코어 평균과 LP-E 평균을 독립 집계합니다.
- **AMD 듀얼 CCD 지원 강화**: 멀티 CCD CPU에서 CPU 모니터의 `CCD 0 평균` / `CCD 1 평균` KPI 카드 및 비교 추이 그래프, 고급 코어 설정의 `CCD 0` / `CCD 1` 코어 그룹 분리 UI를 지원하며 멀티 프로세서 그룹 환경의 절전(Parked) 키 충돌을 방지했습니다.

### v1.0.0
- 최초 공개 릴리스: Intel 하이브리드(P+E) 및 AMD 듀얼 CCD 코어 자동 감지, 2단 프로그램 코어 관리, 실시간 코어 모니터, 한국어/영어 전환, 라이트/다크 테마, 단일 실행 파일 배포.

---

## 라이선스
- [MIT License](LICENSE)를 따릅니다.
- 내장 글꼴 라이선스 및 고지 사항은 [`THIRD-PARTY-NOTICES.txt`](THIRD-PARTY-NOTICES.txt)에서 확인할 수 있습니다.
