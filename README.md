# Monitor Surround

**English** · [한국어](README.ko.md) · [日本語](README.ja.md) · [简体中文](README.zh-CN.md)

Play audio on multiple HDMI and DisplayPort monitors and TVs at the same time. Monitor Surround is a **Windows x64** desktop app that uses WASAPI to send audio to separate playback devices. Move the source or rotate a screen in 3D while you listen.

**[Windows installer](https://github.com/Gameyang/MonitorSurround-web/releases/download/v1.2.1/MonitorSurround-Setup-x64.exe)** · [Portable ZIP](https://github.com/Gameyang/MonitorSurround-web/releases/download/v1.2.1/MonitorSurround-Portable-x64.zip) · [Download site](https://gameyang.github.io/MonitorSurround-web/?lang=en) · [Release v1.2.1](https://github.com/Gameyang/MonitorSurround-web/releases/tag/v1.2.1) · [SHA-256](https://github.com/Gameyang/MonitorSurround-web/releases/download/v1.2.1/SHA256SUMS.txt)

**For agents** · [AGENTS.md](AGENTS.md) · [JSON](docs/monitor-surround.json) · [llms.txt](https://gameyang.github.io/MonitorSurround-web/llms.txt) · [Latest release API](https://api.github.com/repos/Gameyang/MonitorSurround-web/releases/latest)

## Choose an input

| What you want to do | Input | How it works |
| --- | --- | --- |
| Play the same sound on two or more monitors | **Mirror default** | Windows plays the original. The app copies it to the extra outputs. Only those copies receive position effects and delay. |
| Adjust every speaker for a game, movie or music player | **System audio** | Route the player to a separate Windows playback device. Capture that device and exclude it from the app’s outputs to prevent feedback. |
| Play a local file with a known channel layout | **WAV file** | Open a PCM or floating-point WAV. The app uses the channel mask to position 5.1 and 7.1 channels when supplied. |

**System audio** and **WAV file** offer **Simultaneous** for a stereo mix on each output or **Spatial** to distribute channels by speaker position. Under **System audio**, turn on **Track apps by display** (Windows 10 build 20348 or Windows 11+) to separate active apps and orient each source toward the monitor showing its window. System audio receives the channel format of the selected Windows shared-mode device. The app does not create a virtual device, decode Dolby Atmos bitstreams or automatically measure acoustic latency.

<img src="docs/room-en.png" width="620" alt="A 3D listening position facing two landscape monitors and one portrait monitor">

## Install and verify

- **Installer** installs or updates in place for the current user in `%LOCALAPPDATA%\Programs\MonitorSurround`, closing any running copy and preserving `%LOCALAPPDATA%\MonitorSurround` settings. Search Start for **Monitor Surround** or click **Update** in the app header. A desktop shortcut is optional.
- **Portable** users can extract the ZIP and open `MonitorSurround.exe`.
- Both editions include the .NET runtime. The 3D view needs [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/) and WebGL. A basic layout is available if the 3D renderer cannot start.

**Both downloads are unsigned.** If SmartScreen warns you about an unknown publisher, cancel and check the file’s origin. In the download folder, run the PowerShell command for your file and compare the result with [SHA256SUMS.txt](https://github.com/Gameyang/MonitorSurround-web/releases/download/v1.2.1/SHA256SUMS.txt). Matching hashes confirm identical files and cannot establish safety. [Download verification guide](https://gameyang.github.io/MonitorSurround-web/?lang=en#smartscreen)

```powershell
Get-FileHash .\MonitorSurround-Setup-x64.exe -Algorithm SHA256
Get-FileHash .\MonitorSurround-Portable-x64.zip -Algorithm SHA256
```

## Play on multiple monitors

1. In Windows, go to **Settings → System → Sound**. Check that each monitor has an active playback device and choose your usual speaker as the default output.
2. In the app, choose **Mirror default**. The purple **Main** device is the Windows output. Check the extra monitors you want to use. Start at a low volume.
3. Click **Start** and play music. To identify an output, click **Stop**, select its row and click **Test device**. **Test all** also plays test sounds.
4. Click **Save layout** to restore the setup next time. The app leaves the Windows default device unchanged.

## Place speakers in 3D

- Drag the music note to move the sound source. Drag a display to move both of its speakers together. **Shift + drag** changes height. **Distance** changes the distance from the listener along the same direction.
- Right-drag a monitor or enter a yaw angle. **Face listener** points the display at the listening position.
- Select a monitor and open **Display** to adjust its diagonal, width, height, rotation, speaker spacing and distance from the bottom edge. The app reads screen size and orientation from Windows when available. Initial speaker spacing is estimated at 80% of the screen width.
- Drag empty space to orbit the view, scroll to zoom or select **3D**, **Top** or **Front**. Positive X is right, positive Y is forward and positive Z is up.
- Clear **Position effect** to restore the original routing.

## Troubleshooting

| Symptom | Action |
| --- | --- |
| Noise or unexpected feedback | Click **Stop**. Check devices individually at low volume and keep the capture device out of the output list. In mirror mode, **RAW · Bypass effects** requests unprocessed output from supported endpoints. |
| An additional output is too loud | Lower its level or turn off **Match source level**. This option compensates for up to 30 dB of Windows software volume attenuation on the source. |
| Echo or uneven timing | Increase **Delay** gradually on the output you hear first. Use a separate input if the default device also needs adjustment. Displays can have different internal processing delays. |

## Language and saved settings

Stop playback and select **한국어**, **English**, **日本語** or **简体中文** at the top. The window reopens with the current layout. The site remembers its language separately in your browser.

To override the language for one launch, run `.\MonitorSurround.exe --language en`. Supported locale codes are `ko`, `en`, `ja` and `zh-CN`. The app checks the launch option, saved preference, installer choice and Windows display language in that order, with English as the fallback. The launch option selects the UI language only. Playback and routing use the graphical interface.

Both editions share `%LOCALAPPDATA%\MonitorSurround\layout.json` and `%LOCALAPPDATA%\MonitorSurround\language.txt`. Changing the language saves the preference separately. Use **Save layout** to write the speaker configuration.

To uninstall, go to **Settings → Apps → Installed apps → Monitor Surround → Uninstall**. For portable or development copies, close the app and remove that copy and its shortcuts. Uninstalling keeps your shared settings.

## Build and test

Use Windows x64 with the .NET 10 SDK, Node.js and npm. The first build restores the locked Three.js dependency. Run these commands in PowerShell at the repository root.

```powershell
dotnet run --project tests/MonitorSurround.Tests.csproj -c Release -p:RestoreLockedMode=true
dotnet publish MonitorSurround.csproj -c Release -warnaserror -p:RestoreLockedMode=true -o artifacts/publish
```

To create the installer as well, install NSIS 3. The release build used .NET SDK 10.0.405 and NSIS 3.13.

```powershell
.\packaging\release.ps1 -MakeNsis "C:\Program Files (x86)\NSIS\makensis.exe"
```

The script restores dependencies, runs the regression suite and produces the installer, portable ZIP and checksums in `artifacts`.

[Changelog](CHANGELOG.md) · [Third-party notices](THIRD-PARTY-NOTICES.txt)
