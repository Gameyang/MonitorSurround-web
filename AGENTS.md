# Monitor Surround

Windows x64 desktop application for simultaneous audio output to HDMI and DisplayPort monitor or TV speakers. This repository contains the WinForms app, its embedded 3D view, a Windows installer and a static download website.

## Find the right information

- [Release and capability data](docs/monitor-surround.json) and its [public JSON URL](https://gameyang.github.io/MonitorSurround-web/monitor-surround.json) provide OS, architecture, version, artifact names, byte sizes, SHA-256, supported modes, limitations, launch arguments and locale-specific Markdown URLs.
- Use `documentation[locale].controls` for exact UI labels. For example, `documentation.ko.controls["Mirror default"]` returns `기본 출력 복제`.
- [Plain-text index](https://gameyang.github.io/MonitorSurround-web/llms.txt) links to the Markdown files without GitHub’s web UI.
- [Latest GitHub release](https://api.github.com/repos/Gameyang/MonitorSurround-web/releases/latest) is the live source for published downloads. Match its tag to `release.tag` in the JSON before using the recorded hashes. Files in a local `artifacts/` directory can be from a different build.
- The installer and portable ZIP for v1.2.0 are unsigned. A file hash checks byte equality. It does not authenticate a publisher.

| Language | Setup, controls, troubleshooting | Release history |
| --- | --- | --- |
| English | [User guide](README.md) | [Changelog](CHANGELOG.md) |
| 한국어 | [사용법](README.ko.md) | [변경 이력](CHANGELOG.ko.md) |
| 日本語 | [使い方](README.ja.md) | [変更履歴](CHANGELOG.ja.md) |
| 简体中文 | [使用指南](README.zh-CN.md) | [更新日志](CHANGELOG.zh-CN.md) |

## Match a request to a mode

- **Same music on multiple displays** — choose **Mirror default** and select extra endpoints. Windows plays the original. Only the extra endpoints receive position effects and delay.
- **Control every speaker** — choose **System audio** with a separate playback endpoint excluded from outputs, or **WAV file** for local PCM or floating-point audio. Choose **Spatial** to distribute channels by speaker coordinates. **Simultaneous** sends stereo to each device.
- **Automate playback** — the app exposes only a one-launch UI language argument, such as `MonitorSurround.exe --language ja`. Device selection, routing and playback use the GUI. The app has no headless routing API, virtual driver, Atmos bitstream decoder or acoustic measurement system.
- **Settings and removal** — installed and portable copies share `%LOCALAPPDATA%\MonitorSurround\layout.json` and `language.txt`. The installed executable lives separately under `%LOCALAPPDATA%\Programs\MonitorSurround`. Uninstall keeps shared settings.

## Locate the implementation

| Task | Start here |
| --- | --- |
| Startup, controls, updates and profiles | [Program.cs](Program.cs), [MainForm.cs](MainForm.cs), [AppUpdater.cs](AppUpdater.cs), [localization/L.cs](localization/L.cs) |
| WASAPI input, mixing and output | [AudioSession.cs](AudioSession.cs), [MultiSourceBus.cs](MultiSourceBus.cs), [ProcessLoopbackCapture.cs](ProcessLoopbackCapture.cs), [DeviceMixOutput.cs](DeviceMixOutput.cs), [LiveInputBuffer.cs](LiveInputBuffer.cs), [SpeakerBuffer.cs](SpeakerBuffer.cs) |
| Channel positions and physical displays | [SpatialAudio.cs](SpatialAudio.cs), [DisplayDiscovery.cs](DisplayDiscovery.cs), [AppDisplayTracker.cs](AppDisplayTracker.cs), [DisplayEditor.cs](DisplayEditor.cs), [PositionEditor.cs](PositionEditor.cs) |
| Embedded Three.js and fallback view | [RoomRenderer.cs](RoomRenderer.cs), [room/room.js](room/room.js), [LayoutPlot.cs](LayoutPlot.cs) |
| Packaging and binary version | [MonitorSurround.csproj](MonitorSurround.csproj), [release.ps1](packaging/release.ps1), [NSIS script](packaging/MonitorSurround.nsi) |
| GitHub Pages and manual links | [docs/index.html](docs/index.html), [docs/languages.js](docs/languages.js), [docs/llms.txt](docs/llms.txt) |

## Verify a change

Use `node tests/docs.mjs` at the repository root for offline checks of Markdown links, locale coverage and release metadata. Add `--live` to compare the public website, raw Markdown and GitHub release data after deployment.

For the app, use PowerShell on Windows x64 with the .NET 10 SDK, Node.js and npm. The regression suite is an executable project.

```powershell
dotnet run --project tests/MonitorSurround.Tests.csproj -c Release -p:RestoreLockedMode=true
dotnet publish MonitorSurround.csproj -c Release -warnaserror -p:RestoreLockedMode=true -o artifacts/publish
```

The [packaging script](packaging/release.ps1) also needs NSIS 3. It produces local files without publishing them. GitHub Pages serves `docs/` from `main`. The app loads its own embedded `room/` files, independently of that website.
