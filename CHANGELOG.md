# Monitor Surround changelog

**English** · [한국어](CHANGELOG.ko.md) · [日本語](CHANGELOG.ja.md) · [简体中文](CHANGELOG.zh-CN.md)

[English user guide](README.md)

## 1.2.1 · Windows x64

- Eliminated startup echo in **Mirror default** by discarding queued silence/pre-roll frames (`LiveInputBuffer.DiscardPending`) when extra outputs open, so copied speakers join Windows' live stream immediately without starting 130–200 ms behind.
- Reduced live loopback capture period from 40 ms to 20 ms, lowered the minimum **Buffer ms** from 30 ms to 10 ms, and gave **Mirror default** its own 15 ms default buffer preference (`MirrorLatency`).
- Tightened `MultiSourceBus` per-app stream queueing from 15/80 ms to 10/40 ms and pruned descendant processes already covered by an ancestor's `INCLUDE_TARGET_PROCESS_TREE` loopback capture to avoid double-capture phase echo.

The installer and portable app are unsigned. [Check your download](https://gameyang.github.io/MonitorSurround-web/?lang=en#smartscreen)

### Verification

Passed 30 regression tests covering mirror pre-roll discard and ancestor/descendant pruning alongside `-warnaserror` Release publish and NSIS packaging.

## 1.2.0 · Windows x64

- Added **Track apps by display** under **System audio** (Windows 10 build 20348 and Windows 11+) using WASAPI process loopback to separate active applications and orient each soundstage toward the display hosting its window.
- Upgraded both the Three.js 3D room and the 2D fallback layout to display, select, drag and reset multiple concurrent virtual sources, with soft peak limiting across summed outputs.
- Added an in-app **Update** check against GitHub Releases with SHA-256 verification and upgraded the NSIS installer for seamless in-place updates (detecting existing installs, closing running instances automatically, and preserving `layout.json` and `language.txt`).

The installer and portable app are unsigned. [Check your download](https://gameyang.github.io/MonitorSurround-web/?lang=en#smartscreen)

### Verification

Passed 28 regression tests covering screen-oriented spatial routing, multi-source separation, soft limiting, process-tree/display resolution, process loopback initialization, and release checksum parsing, plus `-warnaserror` Release publish and strict NSIS packaging.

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
