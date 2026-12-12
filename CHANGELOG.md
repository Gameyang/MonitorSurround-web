# Monitor Surround

## 1.1.0 · Windows x64

[한국어](https://gameyang.github.io/MonitorSurround-web/?lang=ko) · [English](https://gameyang.github.io/MonitorSurround-web/?lang=en) · [日本語](https://gameyang.github.io/MonitorSurround-web/?lang=ja) · [简体中文](https://gameyang.github.io/MonitorSurround-web/?lang=zh-CN)

- Windows 앱, 3D 배치 화면, 설치·제거 프로그램, 다운로드 홈페이지가 네 언어를 지원합니다.
- 앱에서 재생을 멈추고 상단 언어를 바꾸면 현재 설정을 유지한 채 창이 다시 열립니다. 언어 선택은 스피커 배치와 별도로 저장합니다.
- 홈페이지는 브라우저 언어를 감지하고 선택을 기억합니다. 언어별 3D 배치 예시와 SmartScreen 안내를 추가했습니다.

**코드 서명 안내** · 설치 파일과 포터블 앱 모두 미서명 상태입니다. Windows에서 게시자가 확인되지 않으면 실행을 취소하고 출처를 확인하세요. [파일 확인 방법](https://gameyang.github.io/MonitorSurround-web/#smartscreen)

**Windows x64** · The app, 3D view, installer and website now support Korean, English, Japanese and Simplified Chinese. Stop playback before switching languages in the app. Both downloads are unsigned. [Check your download](https://gameyang.github.io/MonitorSurround-web/?lang=en#smartscreen).

### 검증 범위

회귀 테스트 21개, Windows 언어 전환 및 재실행, 3D 화면 번역, 설치·제거와 포터블 실행을 확인했습니다. 다운로드 페이지는 320, 390, 980, 1366픽셀에서 각 언어의 표시와 선택 저장을 검사했습니다.

## 1.0.0 · Windows x64

첫 공개 버전입니다.

- 기본 Windows 출력을 여러 HDMI·DisplayPort 모니터와 TV에 동시 재생합니다.
- Three.js 3D 보기에서 음악을 들으며 음원 거리, 화면 위치, 가로·세로 방향과 좌우 각도를 조정합니다.
- 내장 스피커의 간격과 높이, 장치별 음량과 지연을 설정하고 저장합니다.
- 시스템 오디오 및 다채널 WAV 입력에 동시 출력과 공간 분배를 제공합니다.
- 한국어 설치 프로그램, 포터블 ZIP, 파일 검증용 SHA-256 목록을 제공합니다.

### 처음 사용하기

설치 후 시작 메뉴에서 **Monitor Surround**를 열거나 ZIP을 풀고 **MonitorSurround.exe**를 실행하세요. **기본 출력 복제**에서 추가 모니터를 체크하고, 낮은 음량에서 **재생 시작**을 누르세요.

기본 출력은 Windows가 직접 재생하므로 이 모드의 위치 효과는 추가 장치에만 적용됩니다. 장치마다 재생 지연이 다를 수 있습니다. 이 버전은 코드 서명이 없습니다.

### 검증 범위

Windows x64에서 오디오 처리와 화면 배치 회귀 테스트 20개를 통과했습니다. 설치 및 제거, 시작 메뉴 등록, 포터블 실행, 3D 보기 표시를 확인했습니다. 디스플레이 모델별 음향 지연과 실제 청취 환경은 다를 수 있습니다.
