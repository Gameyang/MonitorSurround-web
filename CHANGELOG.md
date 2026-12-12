# Monitor Surround changelog

**English** · [한국어](CHANGELOG.ko.md) · [日本語](CHANGELOG.ja.md) · [简体中文](CHANGELOG.zh-CN.md)

[English user guide](README.md)

## 1.1.0 · Windows x64

- The Windows app, 3D view, installer, uninstaller and [download site](https://gameyang.github.io/MonitorSurround-web/?lang=en) support Korean, English, Japanese and Simplified Chinese.
- Stop playback and change the language at the top of the app. The window reopens with the current layout. The language preference is stored separately from speaker positions.
- The website detects the browser language and remembers the selected language. Each version includes a localized 3D preview and SmartScreen guidance.

The installer and portable app are unsigned. If Windows cannot identify the publisher, cancel and verify the source. [Check your download](https://gameyang.github.io/MonitorSurround-web/?lang=en#smartscreen)

### Verification

The release passed 21 regression tests. Windows checks covered language switching, relaunch, 3D labels, installation, removal and portable startup. Site tests covered locale selection and persistence at viewport widths of 320, 390, 980 and 1366 pixels.

## 1.0.0 · Windows x64

First public release.

- Mirror the Windows default output to additional HDMI and DisplayPort monitors and TVs.
- Adjust source distance, monitor position, landscape or portrait orientation and yaw in the Three.js view during playback.
- Configure speaker spacing, mounting height, device gain and delay. Save the layout for future sessions.
- Choose simultaneous playback or spatial routing for system audio and multichannel WAV files.
- Download a Korean installer, a portable ZIP or the SHA-256 checksum list.

### First use

Open **Monitor Surround** in Start or extract the ZIP and run `MonitorSurround.exe`. Select additional displays under **기본 출력 복제** (Mirror default) and click **재생 시작** (Start) at low volume.

Windows plays the original directly. In this mode position effects apply only to the additional outputs. Device latency can vary. This release was unsigned.

### Verification

The release passed 20 audio and layout regression tests on Windows x64. Checks covered installation and removal, Start menu registration, portable startup and the 3D view. Acoustic latency depends on the display and listening environment.
