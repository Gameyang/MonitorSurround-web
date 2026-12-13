<img src="docs/icon.png" width="84" alt="Monitor Surround のアプリアイコン">

# Monitor Surround

[English](README.md) · [한국어](README.ko.md) · **日本語** · [简体中文](README.zh-CN.md)

HDMI・DisplayPort で接続したモニターやテレビの内蔵スピーカーで、音楽、ゲーム、映画の音を同時に再生できる WASAPI 対応の Windows x64 アプリです。再生しながら、3D 画面で音源やモニターの距離、高さ、向きを調整できます。

**[Windows 用インストーラー](https://github.com/Gameyang/MonitorSurround-web/releases/download/v1.2.1/MonitorSurround-Setup-x64.exe)** · [ポータブル ZIP](https://github.com/Gameyang/MonitorSurround-web/releases/download/v1.2.1/MonitorSurround-Portable-x64.zip) · [ダウンロードページ（日本語）](https://gameyang.github.io/MonitorSurround-web/?lang=ja) · [リリース情報](https://github.com/Gameyang/MonitorSurround-web/releases/tag/v1.2.1)

エージェント向け資料 · [AGENTS.md](AGENTS.md) · [JSON](docs/monitor-surround.json) · [llms.txt](https://gameyang.github.io/MonitorSurround-web/llms.txt) · [GitHub Releases API](https://api.github.com/repos/Gameyang/MonitorSurround-web/releases/latest)

複数のモニターで同じ音を再生するには **既定の出力を複製** を選びます。すべての出力に位置効果を適用するには、別の再生デバイスを使う **システム音声** または **WAV ファイル** を選びます。アプリは仮想再生デバイスを作成しません。

<img src="docs/room-ja.png" width="620" alt="横向きのモニター 2 台と縦向きのモニター 1 台を配置した例">

## インストールと起動

- **インストール版**は、現在のユーザーの `%LOCALAPPDATA%\Programs\MonitorSurround` にインストールされ、上書きアップデート時は実行中のアプリを自動終了して設定を保持します。アプリ上部の **アップデート** ボタンから SHA-256 検証付きで更新できます。スタートメニューで **Monitor Surround** を検索してください。デスクトップのショートカットは、インストール時に作成するかどうかを選べます。
- **ポータブル版**は、ZIP を展開して `MonitorSurround.exe` を起動してください。
- .NET ランタイムを同梱しています。3D 表示には WebGL と [Microsoft Edge WebView2 ランタイム](https://developer.microsoft.com/microsoft-edge/webview2/)が必要です。3D 画面を開けない場合は、基本の配置画面が表示されます。
- v1.2.1 のインストーラーとポータブル版にはコード署名がありません。ダウンロード先のフォルダーで次のコマンドを実行し、SHA-256 ハッシュを [SHA256SUMS.txt](https://github.com/Gameyang/MonitorSurround-web/releases/download/v1.2.1/SHA256SUMS.txt) の公開値と照合できます。ハッシュが一致しても安全性は保証されません。

```powershell
Get-FileHash .\MonitorSurround-Setup-x64.exe -Algorithm SHA256
Get-FileHash .\MonitorSurround-Portable-x64.zip -Algorithm SHA256
```

### 言語を変更する

- ダウンロードページは、URL で言語を指定していない場合、右上のメニューで選んで保存した言語を使います。選択が保存されていない場合はブラウザーの優先言語を使います。
- インストール時に言語を選べます。アプリは保存済みの言語を優先し、保存されていない場合はインストール時の言語または Windows の表示言語を使います。該当する言語がサポート対象外の場合は英語で表示されます。
- アプリで **停止** を押し、上部の **言語** メニューから 한국어、English、日本語、简体中文のいずれかを選びます。現在の配置を保ったままウィンドウが開き直ります。言語は `%LOCALAPPDATA%\MonitorSurround\language.txt` に保存されます。スピーカーの設定を保存するには **配置を保存** を押してください。
- 今回の起動だけ表示言語を指定するには、`.\MonitorSurround.exe --language ja` のように実行します。言語コードは `ko`、`en`、`ja`、`zh-CN` です。コマンドラインで指定できるのは表示言語のみです。再生や出力先の選択はアプリで行います。

### SmartScreen とアンインストール

Windows に「不明な発行元」と表示されることがあります。SmartScreen の警告が出たら、実行を中止して入手先を確認してください。[SmartScreen の警告とダウンロードファイルの確認方法](https://gameyang.github.io/MonitorSurround-web/?lang=ja#smartscreen)

インストール版は Windows の **設定 → アプリ → インストールされているアプリ → Monitor Surround → アンインストール** から削除します。ポータブル版や初期の開発版は、アプリを終了してから実行ファイルとそのショートカットを削除します。別のバージョンでも同じ配置を使う場合は、`%LOCALAPPDATA%\MonitorSurround` の設定ファイルを残してください。

## 複数のモニターで同時に再生する

1. Windows の **設定 → システム → サウンド** で、普段使うスピーカーを既定の出力先に選びます。接続したモニターがそれぞれ再生デバイスとして表示されることを確認します。
2. アプリで **既定の出力を複製** を選び、紫色の **既定** ラベルが付いたデバイスを確認します。追加する出力の **使用** にチェックを入れ、最初は各デバイスの音量を下げておきます。
3. **再生開始** を押して音楽を再生します。音が出ないデバイスがあれば、**停止** を押してそのデバイスの行を選び、**デバイス確認** を押します。**同時テスト** でもテスト音が鳴ります。
4. **配置を保存** を押すと、次回の起動時にも同じ設定を使えます。インストール版とポータブル版は `%LOCALAPPDATA%\MonitorSurround\layout.json` を共有します。このファイルはアンインストール後も残ります。

既定のデバイスでは Windows が音を直接再生し、アプリは選択した追加出力に音を送ります。このモードでは、位置効果と遅延調整は追加出力に適用されます。アプリは Windows の既定の出力先を変更しません。

## すべてのスピーカーの音を調整する

| 入力方法 | 設定 |
| --- | --- |
| **既定の出力を複製** | 既定のデバイスで再生される音を、選択した追加出力に送ります。仮想オーディオデバイスは不要です。 |
| **システム音声** | Windows の音量ミキサーでプレーヤーやゲームの出力先を別の再生デバイスに設定し、アプリの **入力デバイス** にも同じデバイスを指定します。音のループを防ぐため、このデバイスは出力先の選択から外してください。 |
| **WAV ファイル** | PCM または浮動小数点形式の WAV ファイルを開きます。チャンネルマスクを持つ 5.1・7.1 チャンネルの入力は、各チャンネルの方向を反映します。 |

**システム音声** または **WAV ファイル** を使う場合、**同時出力** では各デバイスにステレオ音声を送り、**空間分配** ではスピーカーの配置に合わせて入力チャンネルを振り分けます。システム音声で **アプリ別の画面位置追従**（Windows 10 ビルド 20348 または Windows 11 以降）を有効にすると、アプリごとに音声を分離し、各ウィンドウがあるモニターの方向に複数の仮想音源を配置します。システム音声のチャンネル数は、入力デバイスの Windows 共有モードの形式に従います。Dolby Atmos のビットストリームのデコードには対応していません。

### 再生中に 3D 配置を変更する

- 音符をドラッグすると音源が移動します。モニターをドラッグすると左右の内蔵スピーカーも一緒に移動します。**Shift キーを押しながらドラッグ**すると高さが変わります。**距離**は、聴取位置から見た方向を保ったまま、音源やモニターを近づけたり遠ざけたりします。
- モニターを右ボタンでドラッグするか、画面下の **左右回転** に角度を入力すると、モニターを左右に回転できます。**聴取者に向ける** を押すと、現在の位置から聴取位置のほうに画面が向きます。
- **画面設定**で、画面の対角線の長さ、幅、高さ、回転、内蔵スピーカーの間隔と画面下端からの高さを調整できます。画面サイズと向きは Windows の情報をもとに検出し、左右のスピーカー間隔の初期値は画面幅の 80% です。
- 画面の何もない場所をドラッグすると視点が変わり、マウスホイールで拡大・縮小できます。**立体**、**上面**、**正面** で視点を切り替えられます。
- **位置効果** のチェックを外すと、元の出力方式に戻ります。座標の正方向は、X が右、Y が前、Z が上です。

### 音のトラブルを解決する

- 異音がしたら、まず **停止** を押します。小さな音量でデバイスを一つずつ確認し、入力と出力に同じデバイスを指定していないか確認してください。**既定の出力を複製** では、対応デバイスで **RAW · 効果を無効化** を使うと、デバイスのオーディオ効果をバイパスできます。
- **原音の音量補正** は、Windows が既定のデバイスに適用したソフトウェアによる音量の減衰を、最大 30 dB まで補正します。追加出力の音が大きすぎる場合は、この設定をオフにするか、そのデバイスの音量を下げてください。
- ディスプレイごとに信号処理にかかる時間が異なります。先に聞こえるデバイスの **遅延** を少しずつ増やして揃えてください。既定の出力に使っていたデバイスの遅延も調整する場合は、別の入力を使います。音が実際に届くまでの時間は自動計測されません。

## ソースコードからビルドする

Windows x64 環境に .NET 10 SDK、Node.js と npm が必要です。インストーラーの作成には NSIS 3 も必要です。リリースには .NET SDK 10.0.405 と NSIS 3.13 を使用しました。PowerShell でリポジトリのルートを開いて実行します。

```powershell
.\packaging\release.ps1 -MakeNsis "C:\Program Files (x86)\NSIS\makensis.exe"
```

スクリプトはロックファイルに従って依存関係を復元し、回帰テストと Release ビルドを実行します。インストーラー、ポータブル ZIP、SHA-256 チェックサムは `artifacts` に出力されます。インストーラーが不要な場合は、次の 2 つのコマンドでテストとビルドを実行できます。

```powershell
dotnet run --project tests/MonitorSurround.Tests.csproj -c Release -p:RestoreLockedMode=true
dotnet publish MonitorSurround.csproj -c Release -warnaserror -p:RestoreLockedMode=true -o artifacts/publish
```

[変更履歴](CHANGELOG.ja.md) · [サードパーティーコンポーネントのライセンス](THIRD-PARTY-NOTICES.txt)
