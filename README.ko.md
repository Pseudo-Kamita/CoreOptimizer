# Core Optimizer by Wook (한국어 안내)

[English Documentation (README.md)](README.md)

> [!WARNING]
> **개발 중인 프로그램 안내 및 면책 사항**  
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
  - **일반 단일구조 범용 CPU의 경우 :** 하이브리드/멀티 CCD 구조가 아닌 CPU에서는 성능 이익이 제한적일 수 있음을 사전 안내합니다.(단순 코어 파킹 용도 활용은 가능합니다)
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
