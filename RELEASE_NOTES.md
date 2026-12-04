# Core Optimizer v1.0.1

> [!WARNING]
> **개발 중인 프로그램 안내 / Development Notice**  
> 이 프로그램은 현재 개발 단계에 있습니다. 기능과 동작 방식은 예고 없이 변경될 수 있으므로, 사용 전 주의사항을 확인하신 후 사용하시기 바라며 **모든 결과에 대한 책임은 사용자 본인에게** 있습니다.  
> This utility is under active development. Review all notices before use; **you assume full responsibility for any results from using this software**.

---

## 변경 사항 (한국어)

- **UI 개선**: 체크박스 내부 체크(✓) 표시가 박스 정중앙에 균형 있게 표시되도록 정렬과 도형 비율을 보정했습니다.
- **상단 내비게이션 정리**: 탭 바의 `개발자 정보` 탭을 제거하고, 헤더의 `by Wook` 배지를 클릭해 개발자 정보 화면으로 바로 이동할 수 있도록 변경했습니다.
- **Intel 3계층 하이브리드 (Panther Lake / Meteor Lake) 감지 강화**: Windows 11이 Compute E-코어와 SoC LP-E 코어를 동일한 `EfficiencyClass`로 보고하는 환경에서도 L3 캐시(LLC) 공유 여부를 기준으로 P / E / LP-E 코어를 분리 감지하고, 모니터의 E-코어 평균과 LP-E 평균을 독립 집계합니다.
- **AMD 듀얼 CCD 지원 강화**: 멀티 CCD CPU에서 CPU 모니터의 `CCD 0 평균` / `CCD 1 평균` KPI 카드 및 비교 추이 그래프, 고급 코어 설정의 `CCD 0` / `CCD 1` 코어 그룹 분리 UI를 지원하며 멀티 프로세서 그룹 환경의 절전(Parked) 키 충돌을 방지했습니다.

## What's New (English)

- **UI Polish**: Centered the checkbox checkmark geometry so it sits symmetrically inside each checkbox.
- **Cleaner Navigation Bar**: Removed the standalone `Developer` tab from the navigation strip and made the header `by Wook` badge clickable to open Developer Info directly.
- **Intel 3-Tier Hybrid (Panther Lake / Meteor Lake) Detection**: Separated Compute E-cores and SoC-tile LP-E cores using Last-Level Cache (LLC) sharing even when Windows 11 reports identical `EfficiencyClass` values, and tracked E-Core and LP-E averages independently in CPU Monitor.
- **AMD Dual-CCD Support Enhancements**: Added `CCD 0 Avg` / `CCD 1 Avg` KPI cards and dual comparison sparkline graphs in CPU Monitor, separated `CCD 0` / `CCD 1` core groups in Advanced settings, and keyed parked-core lookups safely across processor groups.

---

## 다운로드 및 무결성 검증 / Download & Verification

1. 아래 **Assets**에서 **`CoreOptimizer.exe`**(단일 실행 파일)를 내려받아 바로 실행할 수 있습니다.
2. 무결성을 확인하려면 **`CoreOptimizer.exe.sha256`**와 PowerShell의 `Get-FileHash CoreOptimizer.exe -Algorithm SHA256` 결과를 비교하세요.

**Full Changelog**: https://github.com/Pseudo-Kamita/CoreOptimizer/compare/v1.0.0...v1.0.1
