<img src="docs/icon.png" width="84" alt="Monitor Surround 앱 아이콘">

# Monitor Surround

[English](README.md) · **한국어** · [日本語](README.ja.md) · [简体中文](README.zh-CN.md)

HDMI·DisplayPort 모니터와 TV의 내장 스피커로 음악, 게임, 영화 소리를 함께 재생하는 WASAPI 기반 Windows x64 앱입니다. 재생을 멈추지 않고 3D 화면에서 음원과 모니터의 거리, 높이, 각도를 조정할 수 있습니다.

**[Windows 설치 파일](https://github.com/Gameyang/MonitorSurround-web/releases/download/v1.2.0/MonitorSurround-Setup-x64.exe)** · [포터블 ZIP](https://github.com/Gameyang/MonitorSurround-web/releases/download/v1.2.0/MonitorSurround-Portable-x64.zip) · [다운로드 페이지](https://gameyang.github.io/MonitorSurround-web/?lang=ko) · [릴리스 정보](https://github.com/Gameyang/MonitorSurround-web/releases/tag/v1.2.0)

**에이전트용 문서** · [AGENTS.md](AGENTS.md) · [JSON](docs/monitor-surround.json) · [llms.txt](https://gameyang.github.io/MonitorSurround-web/llms.txt) · [GitHub Releases API](https://api.github.com/repos/Gameyang/MonitorSurround-web/releases/latest)

기본 스피커에 다른 모니터를 추가할 때는 **기본 출력 복제**를 선택하세요. 모든 출력에 위치 효과를 적용하려면 **시스템 오디오**와 별도 입력 장치를 사용하거나 **WAV 파일**을 여세요. 앱은 가상 재생 장치를 만들지 않습니다.

<img src="docs/room.png" width="620" alt="가로 모니터 두 대와 세로 모니터 한 대를 배치한 예시">

## 설치와 실행

- **설치형**은 현재 사용자의 `%LOCALAPPDATA%\Programs\MonitorSurround` 폴더에 설치되며, 기존 설치를 덮어써 업데이트할 때 실행 중인 앱을 자동으로 종료하고 설정을 유지합니다. 앱 상단 **업데이트** 버튼으로 새 버전을 확인하고 SHA-256 검증 후 바로 업데이트할 수 있습니다. Windows 시작 메뉴에서 **Monitor Surround**를 검색하세요. 바탕 화면 바로 가기는 설치할 때 선택할 수 있습니다.
- **포터블**은 ZIP을 풀고 `MonitorSurround.exe`를 실행하세요.
- .NET 런타임을 포함합니다. 3D 보기는 WebGL과 [Microsoft Edge WebView2 런타임](https://developer.microsoft.com/microsoft-edge/webview2/)을 사용합니다. 3D 화면을 열 수 없을 때는 기본 배치 보기가 표시됩니다.
- v1.2.0은 코드 서명이 없습니다. PowerShell에서 다운로드한 파일에 해당하는 명령을 실행하고 결과를 [SHA256SUMS.txt](https://github.com/Gameyang/MonitorSurround-web/releases/download/v1.2.0/SHA256SUMS.txt)와 대조하세요. 해시가 같아도 안전성이 보장되지는 않습니다.

```powershell
Get-FileHash .\MonitorSurround-Setup-x64.exe -Algorithm SHA256
Get-FileHash .\MonitorSurround-Portable-x64.zip -Algorithm SHA256
```

### 언어 설정

- 홈페이지는 브라우저의 기본 언어를 사용합니다. 오른쪽 위에서 선택한 언어는 브라우저에 저장됩니다.
- 설치할 때 언어를 선택할 수 있습니다. 앱은 저장된 언어를 먼저 사용하고, 설정이 없으면 설치 언어 또는 Windows 표시 언어를 따릅니다. 지원하지 않는 언어의 기본값은 영어입니다.
- 앱에서 **정지**를 누른 뒤 상단 언어 목록에서 한국어, English, 日本語, 简体中文 중 하나를 선택하세요. 현재 배치를 유지한 채 창이 다시 열립니다. 언어는 `%LOCALAPPDATA%\MonitorSurround\language.txt`에 저장되고 스피커 설정은 **배치 저장**을 눌러야 기록됩니다.
- 한 번만 다른 언어로 실행하려면 `.\MonitorSurround.exe --language en`을 사용하세요. `ko`, `en`, `ja`, `zh-CN`을 지원합니다. 명령줄에서는 표시 언어만 지정할 수 있으며, 재생과 장치 선택은 앱에서 조작합니다.

### 설치 확인과 제거

설치 파일과 포터블 앱에 코드 서명이 없어 Windows에서 알 수 없는 게시자로 표시될 수 있습니다. [SmartScreen 경고와 다운로드 파일 확인 방법](https://gameyang.github.io/MonitorSurround-web/?lang=ko#smartscreen)을 참고하세요.

설치형은 Windows **설정 → 앱 → 설치된 앱 → Monitor Surround → 제거**에서 삭제합니다. 포터블 또는 초기 개발판은 앱을 종료한 뒤 해당 실행 파일과 그 파일을 가리키는 바로 가기를 삭제합니다. 다른 버전에서도 배치를 사용하려면 `%LOCALAPPDATA%\MonitorSurround`의 설정을 유지하세요.

## 여러 모니터에서 동시에 듣기

1. **Windows 설정 → 시스템 → 소리**에서 평소 재생할 스피커를 기본 출력으로 선택합니다. 연결한 각 모니터가 재생 장치로 표시되는지 확인하세요.
2. 앱의 **기본 출력 복제**에서 보라색 **원본** 장치를 확인하고, 함께 사용할 추가 출력에 체크합니다. 처음에는 각 장치 음량을 낮게 설정하세요.
3. **재생 시작**을 누르고 음악을 켭니다. 소리가 안 들리는 장치는 **정지** 후 해당 행을 선택해 **장치 테스트**로 확인합니다. **동시 테스트**도 테스트음을 재생합니다.
4. **배치 저장**으로 다음 실행에 사용할 설정을 저장합니다. 설치형과 포터블은 `%LOCALAPPDATA%\MonitorSurround\layout.json`을 공유합니다. 앱을 제거해도 이 파일은 유지됩니다.

Windows가 원본 소리를 재생하고 앱이 다른 장치에 복제합니다. 원본에는 앱의 위치 효과와 지연 조절이 적용되지 않습니다. Windows 기본 출력은 앱이 변경하지 않습니다.

## 모든 스피커의 소리 조절하기

| 입력 방식 | 설정 |
| --- | --- |
| 기본 출력 복제 | 기본 장치에 재생되는 소리를 선택한 추가 출력에 보냅니다. 별도 가상 장치 없이 시작할 수 있습니다. |
| 시스템 오디오 | Windows 볼륨 믹서에서 플레이어나 게임을 별도 재생 장치로 보내고 앱의 **소리를 받을 장치**에도 같은 장치를 지정합니다. 피드백 방지를 위해 이 장치는 출력 목록에서 제외하세요. |
| WAV 파일 | PCM 또는 부동소수점 WAV를 엽니다. 채널 마스크가 있는 5.1·7.1 입력은 각 채널의 방향을 반영합니다. |

시스템 오디오와 WAV 파일에서는 **동시 출력**으로 각 장치에 스테레오를 보내거나 **공간 분배**로 스피커의 배치에 따라 입력 채널을 나눌 수 있습니다. 시스템 오디오에서 **앱별 화면 위치 추적**(Windows 10 빌드 20348 또는 Windows 11 이상)을 켜면 활성 앱 소리를 프로세스별로 분리해 각 창이 있는 모니터 방향에 복수 가상 음원으로 배치합니다. 시스템 오디오의 채널 수는 입력 장치의 Windows 공유 모드 형식을 따릅니다. Dolby Atmos 비트스트림 디코딩은 지원하지 않습니다.

### 재생 중 3D 배치 변경

- **음표**를 끌어 음원을 옮기고 **모니터**를 끌어 좌우 내장 스피커를 함께 이동합니다. **Shift + 드래그**로 높이를 바꿉니다. **거리**는 방향을 유지하면서 청취 위치에서 멀어지거나 가까워지도록 조절합니다.
- **마우스 오른쪽 버튼으로 모니터를 끌거나** 아래 각도를 입력해 좌우로 돌립니다. **청취자 방향**은 현재 위치에서 화면을 청취점으로 향하게 합니다.
- **화면 설정**에서 대각선, 가로·세로 길이, 회전 방향, 내장 스피커 간격과 하단 높이를 보정합니다. 화면 크기와 방향은 Windows에서 감지하며 스피커 간격은 처음에 화면 너비의 80%로 추정합니다.
- 화면의 빈 곳을 끌거나 휠을 돌리면 시점과 배율이 바뀝니다. **입체**, **평면**, **정면**을 눌러 다시 맞출 수 있습니다.
- **위치 효과**를 해제하면 원래의 출력 방식으로 돌아갑니다. X는 오른쪽, Y는 앞, Z는 위가 양수입니다.

### 소리 문제 해결

- 이상음이 들리면 **정지**를 먼저 누르세요. 장치별로 낮은 음량에서 확인하고, 입력 장치와 출력 장치가 겹치지 않는지 확인합니다. 기본 출력 복제에서 **RAW · 효과 우회**를 사용하면 지원하는 장치의 오디오 효과를 우회할 수 있습니다.
- **원본 볼륨 보정**은 Windows가 기본 장치에 적용한 소프트웨어 음량 감쇠를 최대 30 dB까지 보정합니다. 추가 출력이 지나치게 크면 이 옵션을 끄거나 장치별 음량을 낮추세요.
- 디스플레이의 신호 처리 시간은 기기마다 다릅니다. 먼저 들리는 장치의 **지연**을 조금씩 늘려 맞추세요. 기본 출력 복제의 원본까지 조절하려면 별도 입력을 사용합니다. 실제 소리의 도착 시간은 자동으로 측정하지 않습니다.

## 소스에서 빌드

Windows x64에서 .NET 10 SDK, Node.js와 npm, NSIS 3을 사용합니다. 릴리스에 사용한 SDK는 10.0.405, NSIS는 3.13입니다. PowerShell에서 저장소 루트를 열고 실행하세요.

```powershell
.\packaging\release.ps1 -MakeNsis "C:\Program Files (x86)\NSIS\makensis.exe"
```

스크립트는 잠금 파일로 의존성을 복원하고 회귀 테스트와 Release 빌드를 실행한 뒤 `artifacts`에 설치 파일, 포터블 ZIP, SHA-256 체크섬을 만듭니다. 설치 프로그램이 필요 없으면 아래 두 명령만 실행하세요.

```powershell
dotnet run --project tests/MonitorSurround.Tests.csproj -c Release -p:RestoreLockedMode=true
dotnet publish MonitorSurround.csproj -c Release -warnaserror -p:RestoreLockedMode=true -o artifacts/publish
```

[변경 이력](CHANGELOG.ko.md) · [외부 구성 요소 라이선스](THIRD-PARTY-NOTICES.txt)
