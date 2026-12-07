# Core Optimizer v1.0.2

> [!WARNING]
> **개발 중인 프로그램 안내 / Development Notice**  
> 이 프로그램은 현재 개발 단계에 있습니다. 기능과 동작 방식은 예고 없이 변경될 수 있으므로, 사용 전 주의사항을 확인하신 후 사용하시기 바라며 **모든 결과에 대한 책임은 사용자 본인에게** 있습니다.  
> This utility is under active development. Review all notices before use; **you assume full responsibility for any results from using this software**.

---

## 개발자 노트 및 변경 사항 (한국어)

실제 다크 모드 환경과 갤럭시 북5 Pro (Intel Core Ultra 7 258V) 환경에서 테스트하면서 발견한 UI 가독성 문제와 모바일 하이브리드 CPU 표기·감지 방식을 다듬고, AMD 모바일 하이브리드(`Zen + Zen c`) 지원 및 README 작동 원리 문서를 추가했습니다.

- **다크 모드 목록 글씨 검은색 오류 수정**
  - 다크 모드 적용 시 **프로그램 관리** 탭의 프로그램 이름과 CPU·GPU·메모리 수치가 검은색으로 남아 보이지 않던 문제를 수정했습니다.
- **상단 CPU 요약의 스레드 수 `(nT)` 표기 통일**
  - Hyper-Threading / SMT 지원 여부에 관계없이 모든 감지 계층에 스레드 수를 일관되게 표시합니다.
  - 예: `i7-13700K` → `8P (16T) + 8E (8T)` / `Meteor Lake` → `6P (12T) + 8E (8T) + 2 LP-E (2T)` / `Core Ultra 7 258V` → `4P (4T) + 4 LP-E (4T)`
- **Intel `P + LP-E` 구조 감지 및 UI 정리 (Lunar Lake 258V 등)**
  - 일반 E-코어 없이 별도 LLC(저전력 아일랜드)에 `LP-E` 코어만 탑재된 CPU를 `4P (4T) + 4 LP-E (4T)`로 정확히 구분합니다.
  - 이 환경에서는 빈 `E-코어 평균` 모니터 카드와 중복되는 `E-코어만` 프리셋을 숨겨 화면을 깔끔하게 정리했습니다. *(기존에 저장한 `config.json` 규칙은 그대로 호환되며, VM/펌웨어의 비정상 LLC 보고로 인한 오분류 방지 검증도 포함했습니다.)*
- **AMD 모바일 하이브리드 (`Zen + Zen c`) 지원 추가**
  - 일부 AMD 모바일 프로세서(Ryzen 7040/8040 일부 모델, Ryzen AI 300 시리즈 등)의 `Zen` 코어와 전력 효율형 `Zen c` 코어를 Windows `EfficiencyClass` 및 `CPUID 0x80000026` 폴백으로 구분하고 전용 프리셋(`Zen 코어만`, `Zen c 코어만` 등)·모니터 라벨·`-SMT` 코어 태그를 지원합니다.
  - *(Windows API / AMD 사양 기반 구현 및 단위 테스트로 검증했으며, 실기 환경에서의 테스트 피드백을 환영합니다.)*
- **미분류 / 신규 CPU 폴백 개선**
  - 제조사나 세부 계층을 시스템에서 판별하기 어려운 CPU는 억지 이름 분류 대신 Windows 작업 관리자처럼 전체 물리 코어 / 논리 스레드 수(`C / T`)로 표시합니다.
- **README 작동 원리 및 내부 구조 가이드 추가**
  - 이 프로그램이 어떻게 동작하는지 궁금하신 분들을 위해 `README.ko.md` / `README.md`에 접이식 토글(`<details>`) 형식의 아키텍처·원리 설명을 추가했습니다.

---

## Developer Notes & What's New (English)

After testing v1.0.1 in Dark Mode and on a Galaxy Book5 Pro (Intel Core Ultra 7 258V), I fixed the Dark Mode text bug, unified per-tier thread count formatting, added AMD mobile hybrid (`Zen + Zen c`) support, and expanded the README with collapsible architecture documentation.

- **Fixed Dark Mode Black Text in Programs Tab**
  - Resolved an issue where application names and CPU/GPU/Memory metrics remained black in Dark Mode (`CleanListBoxStyle` and base control theme foreground propagation).
- **Consistent Per-Tier Thread Counts `(nT)`**
  - Header summaries now consistently display thread counts on every detected tier (e.g., `8P (16T) + 8E (8T)`, `6P (12T) + 8E (8T) + 2 LP-E (2T)`, `4P (4T) + 4 LP-E (4T)`).
- **Improved Intel `P + LP-E` Detection & Clean UI (Lunar Lake 258V, etc.)**
  - Accurately classifies chips whose lower-tier cores sit exclusively on a separate low-power LLC without compute E-cores as `P + LP-E`, hiding the empty `E-Cores Avg` KPI card and duplicate `E-Cores Only` preset while preserving backward compatibility for existing `config.json` files and guarding against per-core LLC reporting anomalies.
- **Added AMD Mobile Hybrid (`Zen + Zen c`) Support**
  - Distinguishes classic `Zen` cores from dense `Zen c` cores using Windows `EfficiencyClass` and AMD `CPUID 0x80000026` fallback, exposing dedicated presets (`Zen Cores Only`, `Zen c Cores Only`), monitor labels, and `-SMT` tags *(implemented and verified against OS/hardware specs via unit tests; real-hardware feedback is very welcome)*.
- **Task-Manager-Style Fallback for Unknown / New CPUs**
  - Displays total physical cores / logical threads (`C / T`) cleanly when vendor or tier metadata cannot be reliably classified.
- **Expandable Architecture & How-It-Works Guide**
  - Added collapsible `<details>` toggles to `README.md` and `README.ko.md` covering the purpose, system architecture diagram, detection pipeline, and Win32 APIs.

---

## 다운로드 및 무결성 검증 / Download & Verification

1. 아래 **Assets**에서 **`CoreOptimizer.exe`**(단일 실행 파일)를 내려받아 바로 실행할 수 있습니다.
2. 무결성을 확인하려면 **`CoreOptimizer.exe.sha256`**와 PowerShell의 `Get-FileHash CoreOptimizer.exe -Algorithm SHA256` 결과를 비교하세요.

**Full Changelog**: https://github.com/Pseudo-Kamita/CoreOptimizer/compare/v1.0.1...v1.0.2
