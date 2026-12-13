<img src="docs/icon.png" width="84" alt="Monitor Surround 应用图标">

# Monitor Surround

[English](README.md) · [한국어](README.ko.md) · [日本語](README.ja.md) · **简体中文**

Monitor Surround 是一款基于 WASAPI 的 Windows x64 应用，可让通过 HDMI 或 DisplayPort 连接的显示器和电视用内置扬声器同时播放音乐、游戏和电影的声音。播放期间可以在 3D 视图中调整声源与显示器的距离、高度和角度。

**[Windows 安装程序](https://github.com/Gameyang/MonitorSurround-web/releases/download/v1.2.0/MonitorSurround-Setup-x64.exe)** · [便携版 ZIP](https://github.com/Gameyang/MonitorSurround-web/releases/download/v1.2.0/MonitorSurround-Portable-x64.zip) · [中文下载页](https://gameyang.github.io/MonitorSurround-web/?lang=zh-CN) · [v1.2.0 发布说明](https://github.com/Gameyang/MonitorSurround-web/releases/tag/v1.2.0)

**自动化代理入口** · [AGENTS.md](AGENTS.md) · [JSON](docs/monitor-surround.json) · [llms.txt](https://gameyang.github.io/MonitorSurround-web/llms.txt) · [GitHub Releases API](https://api.github.com/repos/Gameyang/MonitorSurround-web/releases/latest)

要让多台显示器同时播放相同的声音，请选择 **复制默认输出**。要调整所有输出的位置效果，请选择 **系统音频** 并使用单独的播放设备，或打开 **WAV 文件**。应用不会创建虚拟播放设备。

<img src="docs/room-zh-CN.png" width="620" alt="两台横向显示器和一台纵向显示器的 3D 布局示例">

## 安装和运行

- **安装版**安装到当前用户的 `%LOCALAPPDATA%\Programs\MonitorSurround` 目录，覆盖升级时会自动关闭正在运行的应用并保留设置；也可在应用顶部点击 **检查更新** 通过 SHA-256 校验自动更新。在 Windows 开始菜单搜索 **Monitor Surround**。安装时可选择创建桌面快捷方式。
- **便携版**解压 ZIP 后运行 `MonitorSurround.exe`。
- 应用自带 .NET 运行时。3D 视图使用 WebGL 和 [Microsoft Edge WebView2 运行时](https://developer.microsoft.com/microsoft-edge/webview2/)。如果无法打开 3D 视图，应用会显示基本布局视图。
- v1.2.0 未进行代码签名。可在下载目录打开 PowerShell，运行与下载文件对应的命令，再将结果与 [SHA256SUMS.txt](https://github.com/Gameyang/MonitorSurround-web/releases/download/v1.2.0/SHA256SUMS.txt) 中的 SHA-256 值比较。哈希一致也不能保证文件安全。

```powershell
Get-FileHash .\MonitorSurround-Setup-x64.exe -Algorithm SHA256
Get-FileHash .\MonitorSurround-Portable-x64.zip -Algorithm SHA256
```

### 语言设置

- 主页默认使用浏览器语言。在右上角选择的语言会保存在当前浏览器中。
- 安装时可以选择语言。应用优先使用已保存的语言设置，其次使用安装时选择的语言或 Windows 显示语言。系统语言不受支持时，应用使用英语。
- 在应用中先点击 **停止**，然后在窗口顶部的语言列表中选择 한국어、English、日本語或简体中文。窗口会重新打开，保留当前布局。语言偏好保存在 `%LOCALAPPDATA%\MonitorSurround\language.txt`。扬声器设置须点击 **保存布局** 才会写入文件。
- 若只为本次运行指定语言，请使用 `.\MonitorSurround.exe --language zh-CN`。支持 `ko`、`en`、`ja` 和 `zh-CN`。命令行参数仅用于选择界面语言，播放和输出设备选择请在应用界面中操作。

### 验证下载和卸载

安装程序和便携版均未进行代码签名，Windows 可能会显示发布者未知。参见 [SmartScreen 警告和下载文件验证方法](https://gameyang.github.io/MonitorSurround-web/?lang=zh-CN#smartscreen)。

要卸载安装版，请打开 Windows 的 **设置 → 应用 → 已安装的应用 → Monitor Surround → 卸载**。要移除便携版或早期开发版，请退出应用，再删除对应的可执行文件及指向它的快捷方式。如果还要在其他版本中使用已保存的布局，请保留 `%LOCALAPPDATA%\MonitorSurround` 中的设置。

## 在多台显示器上同时播放

1. 打开 **Windows 设置 → 系统 → 声音**，将平时使用的扬声器设为默认输出，并确认已连接的显示器都出现在播放设备列表中。
2. 在应用中选择 **复制默认输出**，确认以紫色标记为 **原始** 的设备，再勾选要同时使用的其他输出设备。开始前先调低各设备的音量。
3. 点击 **开始播放** 后播放音乐。若有设备无声，点击 **停止**，选中对应的行，再点击 **测试设备**。**同时测试** 也会播放测试音。
4. 点击 **保存布局** 以便下次运行时使用。安装版和便携版共用 `%LOCALAPPDATA%\MonitorSurround\layout.json`，卸载应用后该文件仍会保留。

Windows 直接播放原始声音，应用将声音复制到其他设备。应用的位置效果和延迟调节仅适用于其他输出。Windows 默认输出设备由系统设置决定。

## 调整所有扬声器的声音

| 输入方式 | 设置 |
| --- | --- |
| 复制默认输出 | 将默认设备上播放的声音发送到选中的其他输出设备。无需另外设置虚拟设备。 |
| 系统音频 | 在 Windows 音量混合器中将播放器或游戏的声音发送到单独的播放设备，再在应用的 **音频输入设备** 中选择同一设备。为避免音频回授，请在输出列表中取消勾选该设备。 |
| WAV 文件 | 打开 PCM 或浮点 WAV 文件。带声道掩码的 5.1 或 7.1 输入会按各声道的方向处理。 |

使用系统音频或 WAV 文件时，**同时输出** 会向各设备发送立体声，**空间分配** 会根据扬声器布局分配输入声道。在系统音频下开启 **按屏幕追踪应用声源**（Windows 10 版本 20348 或 Windows 11 及更高版本），可按进程分离各个应用的声音，并在 3D 空间中自动锚定到窗口所在的显示器。系统音频的声道数取决于输入设备的 Windows 共享模式格式。应用不支持 Dolby Atmos 比特流解码。

### 播放期间调整 3D 布局

- 拖动音符可移动声源，拖动显示器可一起移动左右内置扬声器。按住 **Shift** 拖动可调整高度。**距离** 调整声源或扬声器到聆听位置的远近，同时保持方向。
- 按住鼠标右键拖动显示器，或在下方输入旋转角度，即可左右转动显示器。点击 **朝向听者** 会让显示器从当前位置朝向聆听位置。
- 在 **屏幕设置** 中可校准对角线长度、屏幕宽高、旋转方向、内置扬声器间距及其距屏幕底边的高度。屏幕尺寸和方向由 Windows 检测，初始扬声器间距按屏幕宽度的 80% 估算。
- 拖动视图中的空白处可调整视角，滚动鼠标滚轮可缩放。点击 **立体**、**俯视** 或 **正面** 可切换到预设视角。
- 取消勾选 **位置效果** 可恢复原来的输出方式。X 轴向右、Y 轴向前、Z 轴向上为正。

### 排查声音问题

- 听到异常声音时请先点击 **停止**。调低音量逐一检查设备，并确认同一设备未同时用作输入和输出。在 **复制默认输出** 模式下，使用 **RAW · 绕过音效** 可绕过受支持设备的音频效果。
- **补偿原始音量** 可补偿 Windows 对默认设备施加的软件音量衰减，最多 30 dB。如果其他输出过响，请关闭该选项或降低各设备的音量。
- 各显示器的信号处理时间可能不同。逐步增加先出声设备的 **延迟**，直至声音对齐。若也要调整 **复制默认输出** 模式中的原始设备，请改用单独的输入。应用不自动测量声音的实际到达时间。

## 从源代码构建

在 Windows x64 上构建需要 .NET 10 SDK、Node.js 和 npm。生成安装程序还需要 NSIS 3。此版本使用 .NET SDK 10.0.405 和 NSIS 3.13 构建。请在 PowerShell 中进入仓库根目录并运行以下命令。

```powershell
.\packaging\release.ps1 -MakeNsis "C:\Program Files (x86)\NSIS\makensis.exe"
```

脚本会按锁定文件还原依赖项，运行回归测试和 Release 构建，并在 `artifacts` 目录中生成安装程序、便携版 ZIP 和 SHA-256 校验文件。如果只需运行测试和生成应用，请执行以下命令。

```powershell
dotnet run --project tests/MonitorSurround.Tests.csproj -c Release -p:RestoreLockedMode=true
dotnet publish MonitorSurround.csproj -c Release -warnaserror -p:RestoreLockedMode=true -o artifacts/publish
```

[更新日志](CHANGELOG.zh-CN.md) · [第三方组件许可证](THIRD-PARTY-NOTICES.txt)
