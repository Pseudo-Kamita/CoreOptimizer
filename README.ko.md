# Core Optimizer by Wook (한국어 안내)

[English Documentation (README.md)](README.md)

**Core Optimizer**는 **Wook**이 개발한 광고·유료 플랜 알림 없이 깔끔한 단일 파일(`CoreOptimizer.exe`)로 동작하는 **하이브리드 CPU(P+E / 듀얼 CCD) 전용 프로세스 코어 관리 프로그램**입니다.

---

## 주요 특징

- **알림 팝업 없음**: MIT 라이선스 오픈소스로, 부팅 시 결제/업그레이드 알림이 절대 뜨지 않습니다.
- **철저한 사용자 지정 원칙 (Strict Opt-in)**:
  - 사용자가 직접 설정하고 **저장**한 프로그램에만 코어 설정이 적용됩니다.
  - 설정하지 않은 프로그램, 백그라운드 앱, Windows 전원 모드(고성능 강제 전환 등)는 절대 임의로 건드리지 않습니다.
- **다양한 CPU 자동 감지**:
  - **Intel 하이브리드 (P+E)** 데스크톱 & 노트북 지원: i7-13700K, i9-13900K, Core Ultra (Lunar Lake / Meteor Lake / Arrow Lake 등) 자동 인식
  - **AMD 듀얼 CCD** 지원: CCD 0 / CCD 1 자동 구분
  - **일반 범용 CPU 안내**: P+E나 듀얼 CCD 구조가 아닌 CPU에서는 실행 시 성능 이점이 제한적임을 미리 안내합니다.
- **직관적인 2단 관리 화면**:
  1. **실행 중인 프로그램 (미설정)** 목록에서 프리셋(`P-코어만`, `P-코어 물리만`, `E-코어만` 등)을 고르거나 **고급** 버튼으로 코어를 하나씩 선택합니다.
  2. **저장** 버튼을 누르면 즉시 적용되며, 해당 앱이 아래 **설정 저장된 프로그램** 목록으로 이동해 재부팅 후에도 매번 자동 적용됩니다.
- **선택적 자동 시작**: 설정 탭에서 체크박스로 간편하게 켜고 끌 수 있습니다. (원하지 않으면 체크 해제 후 필요할 때만 수동 실행)
- **라이트 / 다크 / 시스템 테마 지원**: Windows 설정을 자동으로 따르거나 라이트/다크 모드를 직접 선택할 수 있습니다.
- **한국어 / English 지원 & 글꼴 배율 조절**: 재시작 없이 즉시 언어를 전환할 수 있으며, 내장 `NanumSquare_ac` 글꼴과 **80%~120%** 실시간 UI 배율 슬라이더를 제공합니다.
- **안정적인 프로세스 목록 & 맞춤 구간 그래프**: 이름순, 메모리, CPU, GPU 사용량별 정렬과 마우스 올림 시 목록 고정, **30초 / 45초 / 60초** 선택형 코어별 실시간 그래프를 제공합니다.
- **개발자 정보 탭**: 앱 헤더의 `Core Optimizer by Wook` 배지 및 **개발자 정보** 탭에서 개발자 연락처/GitHub 링크를 확인할 수 있습니다.
- **단일 실행 파일 배포**: 별도 설치 과정 없이 `CoreOptimizer.exe` 파일 하나만 공유해 바로 실행할 수 있습니다.

---

## 사용 방법

1. [Releases](../../releases)에서 `CoreOptimizer.exe`를 내려받거나 직접 빌드합니다.
2. `CoreOptimizer.exe`를 실행합니다.
3. 위쪽 **실행 중인 프로그램** 목록에서 원하는 앱의 코어 옵션을 고른 뒤 **저장**을 누릅니다.
4. 아래쪽 **설정 저장된 프로그램**으로 이동된 항목은 앞으로 컴퓨터를 재시작하고 해당 앱을 다시 켤 때마다 자동으로 지정 코어가 적용됩니다.
5. **설정** 탭에서 원하는 경우 **Windows 시작 시 자동 실행**을 켤 수 있습니다. (노트북 배터리 환경에서도 정상 동작하도록 구성됨)

### 참고 사항 (안티치트 보호 프로그램)
Vanguard, Easy Anti-Cheat 등 커널 레벨 안티치트가 적용된 일부 게임은 Windows 보안 정책상 일반 프로그램의 코어 강제 변경(`SetProcessAffinityMask`)을 차단합니다. 이 경우 `권한 필요` 상태로 안전하게 표시됩니다.

---

## 소스에서 빌드하기

1. Windows 10/11 환경에서 [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)를 설치합니다.
2. 필요 시 [`src/CoreOptimizer.App/DeveloperInfo.cs`](src/CoreOptimizer.App/DeveloperInfo.cs)에서 GitHub URL, 이메일, 웹사이트 주소를 수정합니다.
3. 아래 명령어를 실행하면 테스트 실행 후 `dist\CoreOptimizer.exe` 단일 실행 파일이 생성됩니다.

```powershell
dotnet test CoreOptimizer.sln -c Release
.\build-release.ps1
```
