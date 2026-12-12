// The Korean HTML is also the no-script version. Only these bundled strings contain markup.
const languages = {
  'en': {
    guide: "Guide",
    headline: "All your screens.<br><em>One soundtrack.</em>",
    lead: "Play the same audio on HDMI and DisplayPort monitors and TVs. Drag the note in the 3D view as you listen to change where the music comes from and how far away it sounds.",
    setup: "Windows installer",
    portable: "Portable ZIP",
    unsigned: "Unsigned app",
    hash: "Check SHA-256",
    release: "Release notes",
    source: "Source",
    original: "Default output",
    mirror: "Extra outputs",
    start: "Getting started",
    step1: "Choose a default speaker",
    body1: "In Windows, open <b>Settings → System → Sound</b> and choose the output you normally use.",
    step2: "Add your other displays",
    body2: "Choose <b>Mirror default</b> in the app and check the other displays. Lower the volume, then press <b>Start</b>.",
    step3: "Adjust as you listen",
    body3: "Drag the note to position the source. Right-drag a monitor to turn it. Click <b>Save layout</b> to keep your changes.",
    question1: "Can I apply positioning to the default output too?",
    answer1: "In mirror mode, Windows plays the original audio directly. Positioning only affects the extra outputs. To control all displays, open a <b>WAV file</b> or use <b>System audio</b> with a separate input device that is not selected for output.",
    question2: "Why do I hear an echo or only one display?",
    answer2: "Use <b>Test device</b> at low volume to identify each output. Displays can have different latencies. Gradually add delay to the output you hear first. Press <b>Stop</b> if you hear unusual noise.",
    question3: "Where do I open the app?",
    answer3: "Search for <b>Monitor Surround</b> in Start. For the portable edition, extract the ZIP and run <b>MonitorSurround.exe</b>. The .NET runtime is included. If WebView2 or WebGL is unavailable, a basic layout replaces the 3D view.",
    question4: "How do I change the language?",
    answer4: "Use the menu at the top right of this page. In the app, stop playback and select a language at the top. The window reopens in that language. Each preference is saved separately, leaving your speaker layout file untouched.",
    question5: "Why does Windows show “Unknown publisher”?",
    answer5: "The installer and portable app are unsigned. If SmartScreen warns you, cancel and check where the file came from. In the download folder, run the relevant PowerShell command below and compare the SHA-256 hash with the published value. Matching hashes do not guarantee safety.",
    manual: "Full guide ↗",
    issues: "Report an issue ↗",
    language: "Language",
    nav: "Navigation",
    alt: "A 3D room with two landscape displays, one portrait display, a sound source and the listener.",
    title: "Monitor Surround — Play audio across multiple monitors"
  },
  'ja': {
    guide: "使い方",
    headline: "複数の画面で<br><em>ひとつの音楽を。</em>",
    lead: "HDMI・DisplayPort 接続のモニターやテレビで同じ音を再生。音楽を聴きながら 3D 画面の音符を動かすと、音の方向と距離が変わります。",
    setup: "Windows 用セットアップ",
    portable: "ポータブル ZIP",
    unsigned: "署名について",
    hash: "SHA-256 を確認",
    release: "リリース情報",
    source: "音源",
    original: "既定の出力",
    mirror: "追加出力",
    start: "再生を始めるには",
    step1: "既定のスピーカーを選ぶ",
    body1: "Windows の <b>設定 → システム → サウンド</b> で、普段使うスピーカーを出力に選びます。",
    step2: "モニターを追加する",
    body2: "アプリで<b>既定の出力を複製</b>を選び、追加するモニターにチェックを入れます。音量を下げて<b>再生開始</b>を押します。",
    step3: "聴きながら調整する",
    body3: "音符をドラッグして音源を移動し、モニターを右ドラッグして向きを変えます。<b>配置を保存</b>で設定を保存します。",
    question1: "既定の出力にも位置効果を適用できますか？",
    answer1: "複製モードでは Windows が既定の出力を直接再生するため、位置効果は追加出力だけに適用されます。すべての画面を調整するには <b>WAV ファイル</b>を開くか、出力に選んでいない別のデバイスを<b>システム音声</b>の入力に指定します。",
    question2: "音がずれたり、片側からしか聞こえない場合は？",
    answer2: "小さな音量で<b>デバイス確認</b>を押し、各出力を確認します。画面ごとに遅延が異なる場合、先に聞こえる出力の遅延を少しずつ増やしてください。異音がしたら<b>停止</b>を押します。",
    question3: "どこから起動できますか？",
    answer3: "スタートメニューで <b>Monitor Surround</b> を検索します。ポータブル版は ZIP を展開し <b>MonitorSurround.exe</b> を起動します。.NET ランタイムは同梱されています。WebView2 または WebGL が使えない場合は基本の配置画面が開きます。",
    question4: "言語を変更するには？",
    answer4: "サイトでは右上のメニューを使います。アプリでは再生を停止して上部の言語を選ぶと、画面がその言語で開き直ります。言語はそれぞれ保存され、スピーカー配置ファイルは変更されません。",
    question5: "Windows で「不明な発行元」と表示されます。",
    answer5: "インストーラーとポータブル版にはコード署名がありません。SmartScreen の警告が出たら実行を中止し、入手先を確認してください。保存先で該当する PowerShell コマンドを実行し、SHA-256 を公開値と比較できます。一致しても安全性は保証されません。",
    manual: "詳細ガイド ↗",
    issues: "問題を報告 ↗",
    language: "言語",
    nav: "ナビゲーション",
    alt: "横向きの画面 2 台と縦向きの画面 1 台、音源と聴取位置の 3D 配置例。",
    title: "Monitor Surround — 複数のモニターで同時再生"
  },
  'zh-CN': {
    guide: "使用方法",
    headline: "多个屏幕<br><em>一起播放音乐。</em>",
    lead: "让通过 HDMI 或 DisplayPort 连接的显示器和电视同时发声。播放音乐时，在 3D 视图中拖动音符即可改变声音的方向和距离。",
    setup: "Windows 安装程序",
    portable: "便携版 ZIP",
    unsigned: "未签名说明",
    hash: "验证 SHA-256",
    release: "发行说明",
    source: "声源",
    original: "默认输出",
    mirror: "其他输出",
    start: "开始播放",
    step1: "选择默认扬声器",
    body1: "在 Windows 的<b>设置 → 系统 → 声音</b>中，选择常用的扬声器作为输出设备。",
    step2: "添加其他显示器",
    body2: "在应用中选择<b>复制默认输出</b>，勾选其他显示器。调低音量后点击<b>开始播放</b>。",
    step3: "边听边调节",
    body3: "拖动音符移动声源，按住鼠标右键拖动显示器来调整角度。点击<b>保存布局</b>即可保存设置。",
    question1: "如何让默认输出也应用位置效果？",
    answer1: "复制模式下，Windows 直接播放原始声音，位置效果仅应用于其他输出。要调整全部显示器，请打开 <b>WAV 文件</b>，或选择未用作输出的其他设备作为<b>系统音频</b>的输入。",
    question2: "声音有回声或只有一台显示器出声怎么办？",
    answer2: "请先调低音量，点击<b>测试设备</b>逐个确认输出。不同显示器的处理时间可能不同，请逐步增加先出声设备的延迟。如果听到异常噪声，请点击<b>停止</b>。",
    question3: "安装后在哪里打开应用？",
    answer3: "在开始菜单中搜索 <b>Monitor Surround</b>。便携版请解压 ZIP 后运行 <b>MonitorSurround.exe</b>。已包含 .NET 运行时。如果 WebView2 或 WebGL 不可用，将显示基本布局。",
    question4: "如何更改语言？",
    answer4: "网站可在右上角切换语言。在应用中，请先停止播放，再从顶部选择语言，窗口将以该语言重新打开。两处的语言偏好分别保存，不会修改扬声器布局文件。",
    question5: "为什么 Windows 提示“未知发布者”？",
    answer5: "安装程序和便携版均未进行代码签名。若 SmartScreen 发出警告，请取消运行并确认文件来源。在下载文件夹中执行下方对应的 PowerShell 命令，将 SHA-256 与发布值进行比较。哈希一致也不能保证文件安全。",
    manual: "详细指南 ↗",
    issues: "报告问题 ↗",
    language: "语言",
    nav: "导航",
    alt: "3D 布局示例，展示两台横屏、一台竖屏、声源和聆听位置。",
    title: "Monitor Surround — 多台显示器同时播放音频"
  }
};

const picker = document.querySelector('#language');
const screenshot = document.querySelector('figure img');
const navigation = document.querySelector('nav');
const description = document.querySelector('meta[name="description"]');
const nodes = [...document.querySelectorAll('[data-text]')];
languages.ko = {
  ...Object.fromEntries(nodes.map(node => [node.dataset.text, node.innerHTML])),
  title: document.title, language: picker.getAttribute('aria-label'),
  nav: navigation.getAttribute('aria-label'), alt: screenshot.alt
};

function matchLanguage(tag) {
  const base = tag?.toLowerCase().split(/[-_]/)[0];
  if (base === 'zh') return 'zh-CN';
  return ['ko', 'ja', 'en'].includes(base) ? base : null;
}

function applyLanguage(code) {
  const copy = languages[code];
  document.documentElement.lang = code;
  document.title = copy.title;
  navigation.setAttribute('aria-label', copy.nav);
  picker.setAttribute('aria-label', copy.language);
  picker.value = code;
  for (const node of nodes) node.innerHTML = copy[node.dataset.text];
  description.content = document.querySelector('.lead').textContent;
  document.querySelector('[property="og:description"]').content = description.content;
  screenshot.src = code === 'ko' ? 'room.png' : 'room-' + code + '.png';
  screenshot.alt = copy.alt;
  const guide = code === 'en' ? 'README.md' : 'README.' + code + '.md';
  document.querySelector('[data-text="manual"]').href = 'https://github.com/Gameyang/MonitorSurround-web/blob/main/' + guide;
}

const url = new URL(location.href);
let saved;
try { saved = localStorage.getItem('monitor-surround-language'); } catch { /* Private browsing */ }
const detected = (navigator.languages || [navigator.language]).map(matchLanguage).find(Boolean);
applyLanguage(matchLanguage(url.searchParams.get('lang')) || matchLanguage(saved) || detected || 'en');
picker.parentElement.hidden = false;
picker.addEventListener('change', () => {
  const code = picker.value;
  applyLanguage(code);
  try { localStorage.setItem('monitor-surround-language', code); } catch { /* The URL still works. */ }
  const next = new URL(location.href);
  next.searchParams.set('lang', code);
  history.replaceState(null, '', next);
});

const notice = document.querySelector('#smartscreen');
document.querySelector('a[href="#smartscreen"]').addEventListener('click', () => { notice.open = true; });
if (location.hash === '#smartscreen') notice.open = true;
