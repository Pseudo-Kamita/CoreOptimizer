# Core Optimizer v1.0.4

## 변경사항 (한국어)

### 1. 설정 저장된 프로그램 `변경` 버튼 상태 개선
- **버튼 문구 및 시각 구분**: **설정 저장된 프로그램** 목록의 `저장` 버튼을 `변경`으로 바꾸고, 변경 사항이 있을 때만 강조 파란색으로 활성화되도록 개선했습니다.
- **미변경 상태 호버 차단**: 토글·드롭다운·고급 옵션에 변경 사항이 없을 때는 채도가 낮은 흐린 회청색 비활성 스타일을 적용하며, 마우스를 올려도 hover 색 변화나 커서 변경이 발생하지 않도록 정리했습니다.
- **`사용자 지정` 복원 처리**: 저장된 `사용자 지정` 규칙에서 프리셋을 다른 값으로 바꿨다가 다시 `사용자 지정`으로 되돌리면 기존 마스크가 복원되며 버튼 상태가 자동으로 비활성화됩니다.

### 2. 긴 프로그램 이름 말줄임 처리 및 창 크기 균형 조정
- **고해상도 DPI·좁은 창 버튼 가림 방지**: **실행 중인 프로그램**과 **설정 저장된 프로그램** 목록에서 긴 프로그램 이름·실행 파일명·요약이 줄바꿈되거나 오른쪽 **고급 / 변경 / 삭제** 버튼을 밀어내지 않도록 `Grid` 기반으로 재구성하고 말줄임(`...`) 및 마우스 오버 툴팁을 적용했습니다.
- **가로폭 및 최소 창 크기 최적화**: 창이 지나치게 넓지 않으면서도 `프로그램 관리` 도구 모음·버튼과 `CPU 모니터` 논리 코어 그래프(가로 5열 기준)가 깔끔하게 유지되도록 기본 창 크기를 **`1080 × 800`**, 최소 크기를 **`1000 × 680`**으로 조정했습니다. (`CPU 모니터`의 논리 코어별 실시간 그래프 영역은 가로 스크롤을 비활성화했습니다.)

### 3. 설정 탭 `업데이트 확인` 위치 이동
- 자주 바꾸지 않는 UI 배율·언어·리프레시 주기 아래쪽까지 스크롤하지 않아도 바로 확인할 수 있도록, **업데이트 확인** 블록을 **테마** 아래, **UI 배율** 바로 위로 이동했습니다.

### 4. 개발자 정보 이름 통일
- 개발자 정보 탭의 개발자 이름 표기를 한국어·영어 모두 **`Dongwook`**으로 통일했습니다. *(상단 `by Wook` 배지는 기존과 동일)*

#### Edge / Windows SmartScreen 다운로드 안내
- `CoreOptimizer.exe` 를 다운로드 받으시면 됩니다.
- 미서명 개인 오픈소스 단일 실행 파일(`.exe`) 특성상 초기 다운로드 누적이 적을 때 Edge에서 `"일반적으로 다운로드되지 않습니다"` 또는 Microsoft Defender SmartScreen 경고가 표시될 수 있습니다. 이는 정상적인 미서명 경고이므로 Edge에서 **더보기(···) → 유지**, 이후 삭제 오른쪽 버튼을 토글다운하여 **"그래도 계속"** 을 선택하시면 됩니다. 이후 다운로드 받은 `.exe` 파일을 실행 시 **추가 정보 → 실행**을 선택해 실행하실 수 있습니다.

---

## What's New (English)

### 1. Stateful `Apply` Button in Saved Programs
- **Clearer Visual Feedback**: Renamed the `Save` button inside **Saved Programs** to `Apply` and highlighted it in accent blue only when a rule actually has pending changes.
- **Zero Hover Distraction When Clean**: When there are no unsaved edits, the button stays in a muted slate-gray disabled style with no hover color shift or hand cursor.
- **Custom Mask Reset**: Switching a saved `Custom` rule to another preset and back restores its saved custom mask and cleanly clears the pending-change state.

### 2. Long Name Ellipsis & Balanced Window Sizing
- **No Clipped Action Buttons on High-DPI / Narrow Windows**: Rebuilt **Running Programs** and **Saved Programs** row name columns with `Grid` + `TextTrimming="CharacterEllipsis"` and tooltips so long names and summaries truncate cleanly instead of pushing **Advanced / Apply / Delete** off screen.
- **Compact Yet Roomy Dimensions**: Tuned the default window size to **`1080 × 800`** and minimum size to **`1000 × 680`** so the window feels compact while comfortably preserving the toolbar and a 5-column per-core graph grid in **CPU Monitor** (`HorizontalScrollBarVisibility="Disabled"`).

### 3. Repositioned Update Check Card in Settings
- Moved **Check for Updates** up to sit directly between **Theme** and **UI Scale** so users can check for updates without scrolling past infrequently changed settings.

### 4. Unified Developer Name Display
- Unified the developer name displayed inside the Developer Info tab to **`Dongwook`** in both Korean and English *(the header `by Wook` badge remains unchanged)*.

#### Edge / Windows SmartScreen Download Guide
- Download `CoreOptimizer.exe` from the Assets below.
- Because `CoreOptimizer.exe` is an unsigned personal open-source executable, SmartScreen may display a warning before enough users download a new release. This is a normal warning for unsigned builds: in Edge, click **More actions (`···`) → Keep**, open the dropdown next to **Delete** and select **Keep anyway**, then click **More info → Run anyway** when launching the downloaded `.exe`.

---

### Verification / 파일 무결성 확인 (SHA-256)
Compare the hash printed by PowerShell with `CoreOptimizer.exe.sha256`:
```powershell
Get-FileHash .\CoreOptimizer.exe -Algorithm SHA256
```

**Full Changelog**: https://github.com/Pseudo-Kamita/CoreOptimizer/compare/v1.0.3...v1.0.4
