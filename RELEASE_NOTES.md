# Core Optimizer v1.0.3

## 변경사항 (한국어)

### 1. 설정 탭 수동 업데이트 확인 (`새 버전 확인`) 추가
- **원칙 유지 (자동 백그라운드 통신·텔레메트리 없음)**: 앱 실행 중이나 시작 시 백그라운드로 네트워크 요청을 전혀 보내지 않으며, 사용자가 **설정** 탭 맨 아래의 **새 버전 확인** 버튼을 직접 눌렀을 때만 GitHub 공개 릴리스 API(`api.github.com/repos/Pseudo-Kamita/CoreOptimizer/releases/latest`)를 1회 익명 조회(8초 타임아웃)합니다.
- **직관적인 상태 표시 및 다운로드 연결**:
  - 최신 버전인 경우 버튼 옆에 흐린 회색으로 `현재 최신 버전입니다 (v1.0.3)`를 표시합니다.
  - 더 새로운 릴리스가 감지되면 강조 색상으로 버전명을 안내하고, 바로 옆에 **최신 파일 다운로드**(릴리스 `.exe` 직접 연결) 및 **릴리스 보기**(GitHub 릴리스 페이지 열기) 버튼을 함께 표시합니다.
  - 오프라인 상태이거나 요청에 실패하면 앱 동작에 영향을 주지 않고 안전하게 안내 문구만 표시합니다.
- **보안 검증**: API 응답에 포함된 다운로드 링크와 릴리스 링크는 공식 GitHub HTTPS 호스트(`github.com` 및 GitHub 공식 릴리스 자산 호스트)인지 검증한 경우에만 열리도록 제한했습니다.

### 2. 문서(`README`) 구조 개편 및 초보자 안내 강화
- **사용 방법 최상단 이동**: 처음 방문한 사용자가 설치·실행 순서를 바로 볼 수 있도록 **사용 방법**을 문서 맨 위로 올리고, **주요 기능**을 그 아래로 배치했습니다.
- **테스트 완료한 환경 명시**: **주요 기능** 하단에 `테스트 완료한 환경 : Core i7 13700K, Core Ultra 258V`를 한국어 및 영문 `README`에 모두 반영했습니다.
- **작동 원리 및 변경 이력 정리**: **작동 원리 및 내부 구조 (펼쳐서 보기)** 토글을 문서 최하단으로 옮기고, `README`의 중복 버전 이력 대신 상세 릴리스 노트를 GitHub Releases에 집중하도록 통합했습니다.

### 3. Edge / Windows SmartScreen 다운로드 안내 (1줄 팁)
- 미서명 개인 오픈소스 단일 실행 파일(`.exe`) 특성상 초기 다운로드 누적이 적을 때 Edge에서 `"일반적으로 다운로드되지 않습니다"` 또는 Microsoft Defender SmartScreen 경고가 표시될 수 있습니다. 이는 정상적인 미서명 경고이므로 Edge에서 **더보기(···) → 유지**, 실행 시 **추가 정보 → 실행**을 선택해 실행하실 수 있습니다.

---

## What's New (English)

### 1. Opt-In Manual Update Check (`Check for Updates`) in Settings
- **Strict Privacy (Zero Background Networking / Telemetry)**: Core Optimizer never performs automatic startup or background update checks. Only when you click **Check for Updates** at the bottom of the **Settings** tab does it perform a single anonymous 8-second-timeout request to the public GitHub Releases API (`api.github.com/repos/Pseudo-Kamita/CoreOptimizer/releases/latest`).
- **Clear Status & Quick Action Buttons**:
  - When already running the latest release, shows `You're up to date (v1.0.3)` in muted gray beside the button.
  - When a newer version is found, highlights the new version tag and displays **Download Latest** (direct `.exe` asset link) and **View Release** (GitHub Release page) buttons.
  - Network failures or timeouts are handled gracefully without affecting core management.
- **URL Allowlist Validation**: Release and asset URLs returned by the API are strictly validated to be official GitHub HTTPS release hosts before launching the browser.

### 2. Documentation (`README`) Reorganization & Clarity Improvements
- **How to Use First**: Moved **How to Use** to the top of `README.md` / `README.ko.md` followed by **Features** so new users can get started immediately.
- **Tested Environments Listed**: Added `Tested Environments: Core i7 13700K, Core Ultra 258V` at the bottom of Features in both English and Korean documentation.
- **Cleaner Layout**: Moved the expandable **How It Works & Architecture** toggles to the very bottom of both READMEs and consolidated detailed version history cleanly into GitHub Releases.

### 3. Edge / Windows Defender SmartScreen Tip
- Because `CoreOptimizer.exe` is an unsigned independent open-source portable binary, Edge or Windows SmartScreen may show a warning before enough users download a new release: choose **More actions (`···`) → Keep** in Edge, and **More info → Run anyway** on launch.

---

### Verification / 파일 무결성 확인 (SHA-256)
Compare the hash printed by PowerShell with `CoreOptimizer.exe.sha256`:
```powershell
Get-FileHash .\CoreOptimizer.exe -Algorithm SHA256
```

**Full Changelog**: https://github.com/Pseudo-Kamita/CoreOptimizer/compare/v1.0.2...v1.0.3
