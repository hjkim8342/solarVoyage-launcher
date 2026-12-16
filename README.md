# 태양계 둘러보기 런처

실제 크기의 태양계를 날아다니는 게임 **태양계 둘러보기** (영문 solarVoyage)의 런처입니다. 런처가 게임을 설치하고, 새 버전이 나오면 업데이트하고, 실행합니다.

## 받기

[릴리스](https://github.com/hjkim8342/solarVoyage-launcher/releases)에서 가장 최근의 **런처** (`launcher-v…`)를 받습니다.

| 운영체제 | 파일 | 설치 |
|---|---|---|
| macOS 12 이상 (Apple Silicon · Intel) | `SolarVoyageLauncher-macOS.dmg` | 열어서 `태양계 둘러보기`를 옆의 Applications로 끌어다 놓고, 응용 프로그램 폴더에서 엽니다 |
| Windows 10 / 11 (64비트) | `SolarVoyageLauncher-Windows.zip` | 압축을 풀고 `SolarVoyageLauncher.exe`를 엽니다 |

런처를 켜고 **설치**를 누르면 게임(약 400 MB)을 받습니다. 이때 Windows는 런처도 제자리에 들어가고 시작 메뉴와 바탕 화면에 바로가기가 생깁니다. 그다음부터는 켤 때마다 새 버전을 확인해서 **업데이트** 버튼을 띄웁니다. 런처 자신도 스스로 업데이트합니다.

### 처음 실행할 때 경고가 뜨면

아직 코드 서명 인증서가 없어서 운영체제가 한 번 경고합니다.

- **macOS:** "확인되지 않은 개발자" → 앱을 **우클릭 → 열기** → 열기. 그래도 막히면 *시스템 설정 → 개인정보 보호 및 보안* 아래쪽의 **그래도 열기**.
- **Windows:** "Windows의 PC 보호" → **추가 정보 → 실행**.

런처가 받은 게임 파일에는 이 경고가 뜨지 않습니다.

## 설치 위치 · 지우기

| | 게임이 설치되는 곳 |
|---|---|
| macOS | `~/Library/Application Support/SolarVoyage` |
| Windows | `%LOCALAPPDATA%\SolarVoyage` |

관리자 권한 없이 사용자 폴더에 설치합니다. 지우려면 위 폴더와 함께 macOS는 응용 프로그램 폴더의 `태양계 둘러보기`, Windows는 시작 메뉴 · 바탕 화면의 바로가기를 지우면 됩니다 (런처의 **설치 폴더 열기**로 바로 열 수 있습니다).

## 이 저장소

- `src/SolarVoyageLauncher` — 런처 (.NET 10 + Avalonia)
- `manifest.json` — 최신 게임 · 런처 버전과 내려받을 주소, 업데이트 소식. 런처가 이 파일을 읽습니다.
- `tools/publish_launcher.sh` — 런처 빌드 · 배포, `tools/manifest.py` — manifest 고치기

게임 자체의 소스는 이 저장소에 없습니다. 게임 빌드는 릴리스 `game-v…`에 올라갑니다.

## 라이선스

글꼴: [Pretendard](https://github.com/orioncactus/pretendard) — SIL Open Font License 1.1 (`src/SolarVoyageLauncher/Assets/Fonts/LICENSE-Pretendard.txt`).
