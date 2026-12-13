using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Text.Json;

namespace MonitorSurround;

internal enum InputMode
{
    SystemAudio,
    Wav,
    DefaultMirror
}

internal sealed class MainForm : Form
{
    internal static readonly Color Background = Color.FromArgb(16, 21, 30);
    internal static readonly Color Surface = Color.FromArgb(24, 32, 45);
    internal static readonly Color Border = Color.FromArgb(49, 62, 81);
    internal static readonly Color Foreground = Color.FromArgb(235, 242, 253);
    internal static readonly Color Muted = Color.FromArgb(169, 187, 210);
    internal static readonly Color Accent = Color.FromArgb(119, 237, 209);
    private static readonly Color Warning = Color.FromArgb(255, 190, 125);
    private static readonly string[] SourceColors = ["#ffc777", "#ff8e72", "#f7d060", "#ff9ecd", "#a9e34b", "#ffa94d"];
    private readonly ComboBox mode = MakeCombo(L.T("입력 방식", "Input", "入力方法", "输入方式"));
    private readonly ComboBox outputMode = MakeCombo(L.T("출력 방식", "Output", "出力方法", "输出方式"));
    private readonly ComboBox capture = MakeCombo(L.T("소리를 받을 장치", "Audio input device", "入力デバイス", "音频输入设备"));
    private readonly CheckBox expand = new() { Text = L.T("스테레오 서라운드 확장", "Expand stereo", "ステレオを拡張", "扩展立体声"), AutoSize = true, Margin = new(0, 9, 12, 0) };
    private readonly CheckBox appTracking = new() { Text = L.T("앱별 화면 위치 추적", "Track apps by display", "アプリ別の画面位置追従", "按屏幕追踪应用声源"), AutoSize = true, Margin = new(0, 9, 12, 0) };
    private readonly CheckBox raw = new() { Text = L.T("RAW · 효과 우회", "RAW · Bypass effects", "RAW · 効果を無効化", "RAW · 绕过音效"), AutoSize = true, Margin = new(0, 9, 12, 0) };
    private readonly CheckBox compensateSource = new() { Text = L.T("원본 볼륨 보정", "Match source level", "原音の音量補正", "补偿原始音量"), AutoSize = true, Margin = new(0, 9, 12, 0) };
    private readonly NumericUpDown latency = new() { Minimum = 10, Maximum = 200, Value = 65, Width = 60, BackColor = Surface, ForeColor = Foreground, Margin = new(0, 6, 0, 0), AccessibleName = L.T("버퍼 밀리초", "Buffer in milliseconds", "バッファー（ミリ秒）", "缓冲（毫秒）") };
    private readonly TextBox file = new() { ReadOnly = true, BorderStyle = BorderStyle.FixedSingle, BackColor = Surface, ForeColor = Foreground, Dock = DockStyle.Fill, AccessibleName = L.T("WAV 파일", "WAV file", "WAV ファイル", "WAV 文件") };
    private readonly Button browse = Button(L.T("파일 열기", "Open file", "開く", "打开文件"));
    private readonly Button refresh = Button(L.T("다시 검색", "Rescan", "再検索", "重新扫描"));
    private readonly Button singleTest = Button(L.T("장치 테스트", "Test device", "デバイス確認", "测试设备"));
    private readonly Button sceneTest = Button(L.T("공간 테스트", "Test 3D", "空間テスト", "空间测试"));
    private readonly Button simultaneousTest = Button(L.T("동시 테스트", "Test all", "同時テスト", "同时测试"));
    private readonly Button save = Button(L.T("배치 저장", "Save layout", "配置を保存", "保存布局"));
    private readonly Button start = Button(L.T("재생 시작", "Start", "再生開始", "开始播放"), true);
    private readonly Button stop = Button(L.T("정지", "Stop", "停止", "停止"));
    private readonly Button settings = Button(L.T("Windows 소리 설정", "Windows sound settings", "Windows サウンド設定", "Windows 声音设置"));
    private readonly Button checkUpdate = Button(L.T("업데이트", "Update", "アップデート", "检查更新"));
    private readonly Label summary = TextLabel("", Muted);
    private readonly Label defaultSource = TextLabel("", Foreground);
    private readonly Label hint = TextLabel("", Muted);
    private readonly Label status = TextLabel(L.T("대기 중", "Ready", "待機中", "就绪"), Foreground);
    private readonly DataGridView grid = new();
    private readonly LayoutPlot plot = new();
    private readonly PositionEditor coordinates = new();
    private readonly DisplayEditor panelEditor = new();
    private readonly Button editPanel = Button(L.T("화면 설정", "Display", "画面設定", "屏幕设置"));
    private DisplayPanel?[] panels = [];
    private DisplayInfo?[] physical = [];
    private DisplayInfo[] allDisplays = [];
    private bool editingPanel;
    private readonly CheckBox effect = new() { Text = L.T("위치 효과", "Position effect", "位置効果", "位置效果"), AutoSize = true, Margin = new(6, 8, 18, 0) };
    private readonly Button orbit = Button(L.T("입체", "3D", "立体", "立体"));
    private readonly Button topView = Button(L.T("평면", "Top", "上面", "俯视"));
    private readonly Button frontView = Button(L.T("정면", "Front", "正面", "正面"));
    private readonly Label turnLabel = TextLabel(L.T("좌우 회전", "Yaw", "左右回転", "水平旋转"), Muted);
    private readonly PositionEditor.AdjustmentSlider turnSlider = new(180, linear: true)
    {
        AccessibleName = L.T("모니터 좌우 회전", "Display yaw", "モニターの左右回転", "显示器水平旋转"), Dock = DockStyle.Fill, Margin = new(8, 0, 8, 0)
    };
    private readonly NumericUpDown turnDegrees = new()
    {
        AccessibleName = L.T("모니터 회전 각도", "Display angle", "モニターの角度", "显示器旋转角度"), Minimum = -180, Maximum = 180, DecimalPlaces = 1,
        Width = 102, TextAlign = HorizontalAlignment.Right, BackColor = Background, ForeColor = Foreground,
        Anchor = AnchorStyles.Left, Margin = new(0, 0, 8, 0)
    };
    private readonly Button faceListener = Button(L.T("청취자 방향", "Face listener", "聴取者に向ける", "朝向听者"));
    private readonly Button faceFront = Button("0°");
    private bool updatingAngle;
    private readonly Button selectMusic = Button(L.T("음원", "Source", "音源", "声源"));
    private readonly Button resetPosition = Button(L.T("위치 초기화", "Reset", "リセット", "重置位置"));
    private readonly Label selectedName = TextLabel("", Foreground);
    private readonly Label positionHint = TextLabel("", Muted);
    private SoundPosition music;
    private int selected;
    private string? selectedSourceId = "default";
    private bool testing;
    private readonly System.Windows.Forms.Timer meterTimer = new() { Interval = 80 };
    private readonly Profile profile;
    private Endpoint[] devices = [];
    private Endpoint? windowsDefault;
    private AudioSession? audio;
    private AppDisplayTracker? appTracker;
    private TrackedApp[] trackedApps = [];
    private readonly Dictionary<string, SoundPosition> manualSourceOverrides = new(StringComparer.OrdinalIgnoreCase);
    private long lastAppPoll;
    private bool pollingApps;
    private string? activeMirrorInput;
    private long lastDefaultCheck;
    private int mirrorLatency;
    private int systemLatency;
    private bool selectedSimultaneous;
    private bool refreshing;
    private bool checkingUpdate;
    private CancellationTokenSource? updateCancel;
    private InputMode SelectedInput => (InputMode)mode.SelectedIndex;

    private readonly ComboBox language = MakeCombo(L.T("언어", "Language", "言語", "语言"));
    internal sealed record ResumeState(Profile Settings, Rectangle Bounds, bool Maximized, string? DeviceId);
    public ResumeState? Resume { get; private set; }

    public MainForm(ResumeState? resume = null)
    {
        Text = "Monitor Surround";
        using var iconStream = typeof(MainForm).Assembly.GetManifestResourceStream("MonitorSurround.ico")!;
        Icon = new Icon(iconStream, 64, 64);
        AccessibleName = Text;
        BackColor = Background;
        ForeColor = Foreground;
        Font = new Font(L.Font, 9.5f);
        AutoScaleMode = AutoScaleMode.Dpi;
        MinimumSize = new Size(1130, 748);
        ClientSize = new Size(1340, 855);
        StartPosition = FormStartPosition.CenterScreen;
        string? profileError = null;
        profile = resume?.Settings ?? Profile.Load(out profileError);
        if (resume != null)
        {
            StartPosition = FormStartPosition.Manual;
            Bounds = resume.Bounds;
            if (resume.Maximized) WindowState = FormWindowState.Maximized;
        }
        music = profile.Music is { X: >= -20 and <= 20, Y: >= -20 and <= 20, Z: >= -20 and <= 20 } saved
            ? saved : SoundPosition.Default;
        effect.Checked = profile.PositionEffect;

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new(20, 14, 20, 14), ColumnCount = 1, RowCount = 4 };
        layout.RowStyles.Add(new(SizeType.Absolute, 64));
        layout.RowStyles.Add(new(SizeType.Absolute, 100));
        layout.RowStyles.Add(new(SizeType.Percent, 100));
        layout.RowStyles.Add(new(SizeType.Absolute, 90));
        Controls.Add(layout);
        layout.Controls.Add(BuildHeader(), 0, 0);
        layout.Controls.Add(BuildInput(), 0, 1);
        layout.Controls.Add(BuildWorkspace(), 0, 2);
        layout.Controls.Add(BuildFooter(), 0, 3);

        mode.Items.AddRange([L.T("시스템 오디오", "System audio", "システム音声", "系统音频"), L.T("WAV 파일", "WAV file", "WAV ファイル", "WAV 文件"), L.T("기본 출력 복제", "Mirror default", "既定の出力を複製", "复制默认输出")]);
        InputMode initialMode = profile.Input ?? (profile.WavMode ? InputMode.Wav : InputMode.SystemAudio);
        mode.SelectedIndex = Enum.IsDefined(initialMode) ? (int)initialMode : (int)InputMode.DefaultMirror;
        outputMode.Items.AddRange([L.T("공간 분배", "Spatial", "空間分配", "空间分配"), L.T("동시 출력", "Simultaneous", "同時出力", "同时输出")]);
        selectedSimultaneous = profile.Simultaneous;
        outputMode.SelectedIndex = SelectedInput == InputMode.DefaultMirror || selectedSimultaneous ? 1 : 0;
        file.Text = profile.WavPath ?? "";
        expand.Checked = profile.Expand;
        appTracking.Checked = profile.AppDisplayTracking && ProcessLoopbackCapture.IsSupported;
        raw.Checked = profile.Raw;
        compensateSource.Checked = profile.CompensateSource;
        systemLatency = Math.Clamp(profile.Latency, 10, 200);
        mirrorLatency = Math.Clamp(profile.MirrorLatency ?? 15, 10, 200);
        latency.Value = SelectedInput == InputMode.DefaultMirror ? mirrorLatency : systemLatency;

        appTracking.CheckedChanged += (_, _) =>
        {
            if (refreshing) return;
            if (appTracking.Checked) effect.Checked = true;
            UpdateControls();
            UpdateRoom();
        };

        mode.SelectedIndexChanged += (_, _) => Try(() =>
        {
            if (SelectedInput == InputMode.DefaultMirror) windowsDefault = Endpoint.GetDefault();
            outputMode.SelectedIndex = SelectedInput == InputMode.DefaultMirror || selectedSimultaneous ? 1 : 0;
            refreshing = true;
            try
            {
                latency.Value = SelectedInput == InputMode.DefaultMirror ? mirrorLatency : systemLatency;
            }
            finally { refreshing = false; }
            UpdateControls();
            UpdateRoom();
        });
        latency.ValueChanged += (_, _) =>
        {
            if (refreshing) return;
            if (SelectedInput == InputMode.DefaultMirror) mirrorLatency = (int)latency.Value;
            else systemLatency = (int)latency.Value;
        };
        outputMode.SelectedIndexChanged += (_, _) =>
        {
            if (SelectedInput != InputMode.DefaultMirror) selectedSimultaneous = outputMode.SelectedIndex == 1;
            UpdateControls();
        };
        capture.SelectedIndexChanged += (_, _) => UpdateControls();
        browse.Click += (_, _) =>
        {
            using var picker = new OpenFileDialog { Filter = L.T("WAV 오디오 (*.wav)|*.wav", "WAV audio (*.wav)|*.wav", "WAV オーディオ (*.wav)|*.wav", "WAV 音频 (*.wav)|*.wav"), Title = L.T("재생할 WAV 파일 선택", "Select a WAV file", "再生する WAV ファイルを選択", "选择要播放的 WAV 文件") };
            if (picker.ShowDialog(this) == DialogResult.OK)
            {
                file.Text = picker.FileName;
                UpdateControls();
            }
        };
        settings.Click += (_, _) => Try(() => Process.Start(new ProcessStartInfo("ms-settings:sound") { UseShellExecute = true }));
        checkUpdate.Click += async (_, _) => await CheckForUpdatesAsync();
        refresh.Click += (_, _) => Try(() =>
        {
            RefreshDevices();
            ShowStatus(L.F("출력 장치 {0}개를 찾았습니다.", "Outputs found: {0}.", "出力デバイスを {0} 台検出しました。", "找到 {0} 个输出设备。", devices.Length));
        });
        save.Click += (_, _) => Try(SaveProfile);
        start.Click += (_, _) => Try(() => Play());
        stop.Click += (_, _) => End(L.T("정지했습니다.", "Stopped.", "停止しました。", "已停止。"));
        singleTest.Click += (_, _) => Try(() => Play(PlaybackTest.Device));
        sceneTest.Click += (_, _) => Try(() => Play(PlaybackTest.Spatial));
        simultaneousTest.Click += (_, _) => Try(() => Play(PlaybackTest.Simultaneous));
        meterTimer.Tick += (_, _) => UpdateMeters();
        plot.ItemSelected += SelectItem;
        plot.SourceSelected += SelectSource;
        plot.RendererFailed += message => ShowStatus(message, true);
        plot.Moved += MoveItem;
        plot.SourceMoved += MoveSource;
        plot.Turned += TurnPanel;
        turnSlider.Changed += value => TurnPanel((decimal)Math.Round(value));
        turnDegrees.ValueChanged += (_, _) =>
        {
            if (!updatingAngle) TurnPanel(turnDegrees.Value);
        };
        faceFront.Click += (_, _) => TurnPanel(0);
        faceListener.Click += (_, _) =>
        {
            if (selected > 0) TurnPanel(ReadRows()[selected - 1].Setup.FacingYaw);
        };
        coordinates.Moved += point =>
        {
            if (selected == 0 && selectedSourceId != null) MoveSource(selectedSourceId, point);
            else MoveItem(point);
        };
        editPanel.Click += (_, _) =>
        {
            editingPanel = !editingPanel;
            UpdateRoom();
        };
        panelEditor.Changed += ChangePanel;
        panelEditor.Restore += () =>
        {
            RefreshPanelInfo();
            if (selected != 0) ChangePanel(DetectPanel(selected - 1, null));
        };
        plot.ViewChanged += view =>
        {
            foreach (var (button, camera) in new[] { (orbit, RoomView.Orbit), (topView, RoomView.Top), (frontView, RoomView.Front) })
            {
                button.ForeColor = view == camera ? Accent : Foreground;
                button.FlatAppearance.BorderColor = view == camera ? Accent : Border;
            }
        };
        orbit.Click += (_, _) => plot.SetView(RoomView.Orbit);
        topView.Click += (_, _) => plot.SetView(RoomView.Top);
        frontView.Click += (_, _) => plot.SetView(RoomView.Front);
        plot.SetView(RoomView.Orbit);
        selectMusic.Click += (_, _) => SelectSource(trackedApps.FirstOrDefault()?.Id ?? "default");
        resetPosition.Click += (_, _) =>
        {
            if (selected == 0 && selectedSourceId != null &&
                !string.Equals(selectedSourceId, "default", StringComparison.OrdinalIgnoreCase))
            {
                manualSourceOverrides.Remove(selectedSourceId);
                UpdateRoom(apply: true);
                return;
            }
            if (selected == 0) MoveSource("default", SoundPosition.Default.Center);
            else MoveItem(DefaultSetup(selected - 1).Center);
        };
        effect.CheckedChanged += (_, _) =>
        {
            if (!refreshing) UpdateRoom(apply: true);
        };

        Shown += (_, _) =>
        {
            Try(RefreshDevices);
            if (resume?.DeviceId != null)
                SelectItem(Array.FindIndex(devices, item => item.Id == resume.DeviceId) + 1);
            plot.StartRenderer();
            if (profileError != null) ShowStatus(profileError, true);
        };
        Activated += (_, _) =>
        {
            if (audio == null && SelectedInput == InputMode.DefaultMirror && devices.Length > 0)
                Try(() =>
                {
                    windowsDefault = Endpoint.GetDefault();
                    UpdateControls();
                    UpdateRoom();
                });
        };
        FormClosed += (_, _) =>
        {
            updateCancel?.Cancel();
            updateCancel?.Dispose();
            meterTimer.Dispose();
            appTracker?.Dispose();
            audio?.Dispose();
        };
    }

    private Control BuildHeader()
    {
        var top = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Margin = Padding.Empty };
        top.ColumnStyles.Add(new(SizeType.Absolute, 58));
        top.ColumnStyles.Add(new(SizeType.Percent, 100));
        top.ColumnStyles.Add(new(SizeType.AutoSize));
        top.RowStyles.Add(new(SizeType.Absolute, 52));
        var title = TextLabel("Monitor Surround", Foreground);
        title.Font = new Font(Font.FontFamily, 20, FontStyle.Bold);
        var logo = new PictureBox
        {
            Image = Icon!.ToBitmap(), SizeMode = PictureBoxSizeMode.Zoom,
            Dock = DockStyle.Fill, Margin = new Padding(0, 2, 10, 2), AccessibleName = "Monitor Surround"
        };
        logo.Disposed += (_, _) => logo.Image?.Dispose();
        top.Controls.Add(logo, 0, 0);
        top.Controls.Add(title, 1, 0);
        language.Dock = DockStyle.None;
        language.Width = 122;
        language.Margin = new(0, 6, 12, 0);
        language.Items.AddRange(L.Names);
        language.SelectedIndex = Array.IndexOf(L.Codes, L.Code);
        language.SelectionChangeCommitted += (_, _) => BeginInvoke(() => Try(SwitchLanguage));
        top.Controls.Add(Row(language, checkUpdate, settings, save), 2, 0);
        return top;
    }

    private Control BuildInput()
    {
        var card = Card(3, 3);
        card.ColumnStyles.Add(new(SizeType.Absolute, 211));
        card.ColumnStyles.Add(new(SizeType.Percent, 100));
        card.ColumnStyles.Add(new(SizeType.AutoSize));
        card.RowStyles.Add(new(SizeType.Absolute, 22));
        card.RowStyles.Add(new(SizeType.Absolute, 34));
        card.RowStyles.Add(new(SizeType.Percent, 100));
        card.Controls.Add(TextLabel(L.T("입력 방식", "Input", "入力方法", "输入方式"), Muted), 0, 0);
        var inputLabel = TextLabel(L.T("소리를 받을 장치 또는 파일", "Input device or file", "入力デバイスまたはファイル", "输入设备或文件"), Muted);
        card.Controls.Add(inputLabel, 1, 0);
        card.Controls.Add(mode, 0, 1);
        var sourceField = new Panel { Dock = DockStyle.Fill, Margin = new(0, 2, 0, 0) };
        sourceField.Controls.Add(file);
        sourceField.Controls.Add(capture);
        sourceField.Controls.Add(defaultSource);
        capture.Dock = DockStyle.Fill;
        card.Controls.Add(sourceField, 1, 1);
        card.Controls.Add(browse, 2, 1);
        card.Controls.Add(hint, 0, 2);
        card.SetColumnSpan(hint, 3);
        return card;
    }

    private Control BuildWorkspace()
    {
        var panels = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, Margin = Padding.Empty };
        panels.ColumnStyles.Add(new(SizeType.Percent, 58));
        panels.ColumnStyles.Add(new(SizeType.Percent, 42));
        panels.RowStyles.Add(new(SizeType.Percent, 100));
        panels.RowStyles.Add(new(SizeType.Absolute, 250));

        var room = Card(1, 4);
        room.Margin = new(0, 0, 10, 8);
        room.RowStyles.Add(new(SizeType.Absolute, 43));
        room.RowStyles.Add(new(SizeType.Percent, 100));
        room.RowStyles.Add(new(SizeType.Absolute, 49));
        room.RowStyles.Add(new(SizeType.Absolute, 32));
        Button ViewStep(string arrow, int delta)
        {
            var button = Button(arrow);
            button.Padding = Padding.Empty;
            button.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            button.MinimumSize = new Size(42, 36);
            button.AccessibleName = delta < 0 ? L.T("시점 왼쪽 회전", "Rotate view left", "視点を左に回転", "向左旋转视角") : L.T("시점 오른쪽 회전", "Rotate view right", "視点を右に回転", "向右旋转视角");
            button.Click += (_, _) => plot.OrbitBy(delta);
            return button;
        }
        room.Controls.Add(Toolbar(Title(L.T("3D 공간", "3D room", "3D 空間", "3D 空间")), effect, ViewStep("◀", -15), orbit, topView, frontView,
            ViewStep("▶", 15)), 0, 0);
        room.Controls.Add(plot, 0, 1);
        var turn = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 5, RowCount = 1, Margin = new(0, 5, 0, 0) };
        turn.ColumnStyles.Add(new(SizeType.AutoSize));
        turn.ColumnStyles.Add(new(SizeType.Percent, 100));
        for (int i = 0; i < 3; i++) turn.ColumnStyles.Add(new(SizeType.AutoSize));
        turn.Controls.Add(turnLabel, 0, 0);
        turn.Controls.Add(turnSlider, 1, 0);
        turn.Controls.Add(turnDegrees, 2, 0);
        turn.Controls.Add(faceFront, 3, 0);
        turn.Controls.Add(faceListener, 4, 0);
        room.Controls.Add(turn, 0, 2);
        room.Controls.Add(TextLabel(L.T("우클릭 드래그로 회전  ·  Shift로 높이  ·  ◀ ▶ 시점  ·  휠 확대", "Right-drag to rotate  ·  Shift for height  ·  ◀ ▶ view  ·  Scroll to zoom", "右ドラッグで回転  ·  Shift で高さ  ·  ◀ ▶ 視点  ·  ホイールで拡大", "右键拖动旋转  ·  Shift 调整高度  ·  ◀ ▶ 视角  ·  滚轮缩放"), Muted), 0, 3);
        panels.Controls.Add(room, 0, 0);
        panels.SetRowSpan(room, 2);

        var devicesCard = Card(1, 4);
        devicesCard.RowStyles.Add(new(SizeType.Absolute, 40));
        devicesCard.RowStyles.Add(new(SizeType.Absolute, 28));
        devicesCard.RowStyles.Add(new(SizeType.Percent, 100));
        devicesCard.RowStyles.Add(new(SizeType.Absolute, 42));
        devicesCard.Controls.Add(Toolbar(Title(L.T("출력 장치", "Output devices", "出力デバイス", "输出设备")), refresh), 0, 0);
        devicesCard.Controls.Add(summary, 0, 1);
        ConfigureGrid();
        devicesCard.Controls.Add(grid, 0, 2);
        devicesCard.Controls.Add(Row(singleTest, simultaneousTest, sceneTest), 0, 3);
        panels.Controls.Add(devicesCard, 1, 0);

        var inspector = Card(1, 3);
        inspector.RowStyles.Add(new(SizeType.Absolute, 43));
        inspector.RowStyles.Add(new(SizeType.Absolute, 28));
        inspector.RowStyles.Add(new(SizeType.Percent, 100));
        selectedName.Font = new Font(Font.FontFamily, 12, FontStyle.Bold);
        selectedName.AutoSize = false;
        selectedName.AutoEllipsis = true;
        inspector.Controls.Add(Toolbar(selectedName, editPanel, selectMusic, resetPosition), 0, 0);
        inspector.Controls.Add(positionHint, 0, 1);
        var editor = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
        editor.Controls.Add(coordinates);
        editor.Controls.Add(panelEditor);
        inspector.Controls.Add(editor, 0, 2);
        panels.Controls.Add(inspector, 1, 1);
        return panels;
    }

    private static Control Toolbar(Control title, params Control[] tools)
    {
        var bar = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        bar.ColumnStyles.Add(new(SizeType.Percent, 100));
        bar.ColumnStyles.Add(new(SizeType.AutoSize));
        bar.Controls.Add(title, 0, 0);
        bar.Controls.Add(Row(tools), 1, 0);
        return bar;
    }

    private Control BuildFooter()
    {
        var footer = Card(2, 2);
        footer.ColumnStyles.Add(new(SizeType.Percent, 100));
        footer.ColumnStyles.Add(new(SizeType.AutoSize));
        footer.RowStyles.Add(new(SizeType.Absolute, 42));
        footer.RowStyles.Add(new(SizeType.Percent, 100));
        outputMode.Dock = DockStyle.None;
        outputMode.Width = 165;
        footer.Controls.Add(Row(TextLabel(L.T("출력 방식", "Output", "出力方法", "输出方式"), Muted), outputMode, expand, appTracking, raw, compensateSource,
            TextLabel(L.T("버퍼 ms", "Buffer ms", "バッファー ms", "缓冲 ms"), Muted), latency), 0, 0);
        footer.Controls.Add(Row(start, stop), 1, 0);
        status.AutoEllipsis = true;
        footer.Controls.Add(status, 0, 1);
        footer.SetColumnSpan(status, 2);
        return footer;
    }

    private void ConfigureGrid()
    {
        grid.Dock = DockStyle.Fill;
        grid.Margin = Padding.Empty;
        grid.AccessibleName = L.T("출력 장치와 스피커 좌표", "Outputs and speaker positions", "出力とスピーカー座標", "输出设备和扬声器坐标");
        grid.BackgroundColor = Surface;
        grid.BorderStyle = BorderStyle.None;
        grid.GridColor = Border;
        grid.EnableHeadersVisualStyles = false;
        grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle { BackColor = Background, ForeColor = Muted, SelectionBackColor = Background };
        grid.DefaultCellStyle = new DataGridViewCellStyle { BackColor = Surface, ForeColor = Foreground, SelectionBackColor = Border, SelectionForeColor = Foreground };
        grid.RowHeadersVisible = false;
        grid.RowTemplate.Height = 31;
        grid.ColumnHeadersHeight = 34;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.AllowUserToResizeRows = false;
        grid.MultiSelect = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = L.T("사용", "On", "使用", "启用"), Width = 56, SortMode = DataGridViewColumnSortMode.NotSortable });
        grid.Columns.Add(Column("#", 30, true));
        var device = Column(L.T("장치", "Device", "機器", "设备"), 126, true);
        device.MinimumWidth = 105;
        device.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        grid.Columns.Add(device);
        grid.Columns.AddRange(Column("X", 58), Column("Y", 58), Column("Z", 58),
            Column(L.T("폭", "Width", "幅", "宽度"), 56), Column("dB", 45), Column(L.T("지연", "Delay", "遅延", "延迟"), 57), Column(L.T("레벨", "Level", "レベル", "电平"), 57, true));
        for (int axis = 3; axis <= 5; axis++) grid.Columns[axis].Visible = false;
        foreach (int index in new[] { 0, 6, 8, 9 })
        {
            var column = grid.Columns[index];
            column.Width = Math.Max(column.Width, TextRenderer.MeasureText(column.HeaderText, Font).Width + 14);
        }
        grid.Columns[6].ToolTipText = L.T("좌우 스피커 간격 (m) · 화면 설정에서 크기와 회전을 조정합니다.", "Speaker spacing (m) · Use Display to adjust size and rotation.", "左右のスピーカー間隔 (m) · 画面設定でサイズと回転を調整します。", "左右扬声器间距 (m) · 在屏幕设置中调整尺寸和旋转角度。");
        grid.Columns[6].DefaultCellStyle.Format = "0.##";
        grid.Columns[7].ToolTipText = "−30 ~ 0 dB";
        grid.Columns[8].ToolTipText = L.T("디스플레이 자체 지연 차이 보정", "Compensate for display latency", "ディスプレイ間の遅延を補正", "补偿显示器延迟差异");
        grid.Columns[9].ToolTipText = L.T("출력 신호의 피크 레벨 (dBFS)", "Peak output (dBFS)", "出力のピークレベル (dBFS)", "输出信号峰值 (dBFS)");
        grid.CurrentCellDirtyStateChanged += (_, _) =>
        {
            if (grid.IsCurrentCellDirty && grid.CurrentCell is DataGridViewCheckBoxCell)
                grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
        };
        grid.CellValidating += (sender, args) =>
        {
            if (refreshing || args.RowIndex < 0 || args.ColumnIndex is < 3 or > 8) return;
            if (TryNumber(args.FormattedValue, args.ColumnIndex, out decimal value))
            {
                if (args.ColumnIndex != 6 || panels[args.RowIndex] is not { } panel || value <= panel.Width) return;
                ShowStatus(L.F("스피커 간격은 화면 가로 길이 {0:0.####} m까지 지정할 수 있습니다.", "Maximum spacing is the screen width ({0:0.####} m).", "最大間隔は画面幅の {0:0.####} m です。", "扬声器间距不能超过屏幕宽度 {0:0.####} m。", panel.Width), true);
                args.Cancel = true;
                return;
            }
            var (min, max) = Range(args.ColumnIndex);
            ShowStatus(L.F("{0} 값은 {1} ~ {2} 범위로 입력하세요.", "Enter a value between {1} and {2} for {0}.", "{0} は {1} から {2} の範囲で入力してください。", "请将{0}设为 {1} 至 {2} 之间的值。", grid.Columns[args.ColumnIndex].HeaderText, min, max), true);
            args.Cancel = true;
        };
        grid.CellValueChanged += (_, args) =>
        {
            if (refreshing || args.RowIndex < 0 || args.ColumnIndex is not (0 or 6 or 7 or 8)) return;
            if (args.ColumnIndex == 6 && panels[args.RowIndex] is { } panel &&
                TryNumber(grid.Rows[args.RowIndex].Cells[6].Value, 6, out var gap))
                panels[args.RowIndex] = panel with { Spread = Math.Clamp(gap / panel.Width, 0, 1) };
            UpdateRoom(apply: true);
            if (args.ColumnIndex == 0) UpdateControls();
        };
        grid.CurrentCellChanged += (_, _) =>
        {
            if (!refreshing && grid.CurrentRow != null) SelectItem(grid.CurrentRow.Index + 1);
        };
        grid.CellClick += (_, args) =>
        {
            if (args.RowIndex >= 0) SelectItem(args.RowIndex + 1);
        };
    }

    private SpeakerSetup DefaultSetup(int index)
    {
        var device = devices[index];
        if (!device.Display) return new(device.Id, false, 0, 1, 0, 0.45m, 0, 0);
        // One row is an editable starting point. Windows does not supply room coordinates.
        var slots = panels.OfType<DisplayPanel>().Select(p =>
            (p.Rotation is 90 or 270 ? p.Height : p.Width) + 0.16m).ToArray();
        decimal x = slots.Take(index).Sum() + slots[index] / 2 - slots.Sum() / 2;
        return new(device.Id, true, Math.Clamp(Math.Round(x, 2), -20, 20), 1.35m, 0,
            panels[index]!.Spacing, 0, 0, panels[index]);
    }

    private DisplayPanel DetectPanel(int index, SpeakerSetup? setup)
    {
        var detected = physical[index];
        var panel = setup?.Panel is { Width: >= 0.05m and <= 5, Height: >= 0.05m and <= 5,
            Rotation: 0 or 90 or 180 or 270, Spread: >= 0 and <= 1, Bottom: >= 0 and <= 1, Yaw: >= -180 and <= 180 } saved
            ? saved : new DisplayPanel(0.60m, 0.34m, 0);
        if (panel.AutoSize && detected is { Width: >= 0.05m, Height: >= 0.05m })
            panel = panel with { Width = detected.Width, Height = detected.Height };
        if (panel.AutoRotation && detected != null)
            panel = panel with { Rotation = detected.Rotation };
        // Profiles before display detection assigned the same 45 cm default to every model.
        if (setup is { Panel: null, Width: not 0.45m })
            panel = panel with { Spread = Math.Clamp(setup.Width / panel.Width, 0, 1) };
        return panel;
    }

    private void RefreshPanelInfo()
    {
        allDisplays = DisplayDiscovery.Discover();
        physical = devices.Select(device => device.Display
            ? DisplayDiscovery.MatchAudioEndpoint(device.Id, allDisplays) : null).ToArray();
    }

    private void TurnPanel(decimal degrees)
    {
        if (selected == 0 || panels[selected - 1] is not { } panel) return;
        decimal angle = Math.Round(degrees % 360, 1);
        if (angle > 180) angle -= 360;
        if (angle < -180) angle += 360;
        if (angle != panel.Yaw) ChangePanel(panel with { Yaw = angle });
    }

    private void ChangePanel(DisplayPanel value)
    {
        if (selected == 0 || testing || refreshing || !grid.EndEdit()) return;
        int index = selected - 1;
        if (panels[index] == null) return;
        refreshing = true;
        try
        {
            panels[index] = value;
            grid.Rows[index].Cells[6].Value = value.Spacing;
            if (grid.Rows[index].Cells[0].Value is true && !IsOriginal(devices[index]))
                effect.Checked = true;
        }
        finally { refreshing = false; }
        UpdateRoom(apply: true);
    }

    protected override void WndProc(ref Message message)
    {
        base.WndProc(ref message);
        const int displayChange = 0x007E;
        if (message.Msg != displayChange || devices is not { Length: > 0 } || !IsHandleCreated || IsDisposed) return;
        BeginInvoke(() => Try(() =>
        {
            RefreshPanelInfo();
            var rows = ReadRows();
            refreshing = true;
            try
            {
                for (int i = 0; i < rows.Length; i++)
                {
                    if (panels[i] == null) continue;
                    var panel = DetectPanel(i, rows[i].Setup);
                    panels[i] = panel;
                    grid.Rows[i].Cells[6].Value = panel.Spacing;
                }
            }
            finally { refreshing = false; }
            UpdateRoom(apply: true);
        }));
    }

    private void RefreshDevices()
    {
        RememberLayout();
        var previousInput = (capture.SelectedItem as Endpoint)?.Id ?? profile.InputId;
        var existing = selected == 0 ? null : devices[selected - 1].Id;
        var found = Endpoint.Discover();
        refreshing = true;
        try
        {
            devices = found;
            RefreshPanelInfo();
            panels = devices.Select((device, index) => device.Display
                ? DetectPanel(index, profile.Speakers.GetValueOrDefault(device.Id)) : null).ToArray();
            windowsDefault = devices.FirstOrDefault(device => device.Default);
            grid.Rows.Clear();
            capture.Items.Clear();
            capture.Items.AddRange(devices);
            capture.SelectedItem = devices.FirstOrDefault(item => item.Id == previousInput)
                ?? devices.FirstOrDefault(item => !item.Display && item.Default)
                ?? devices.FirstOrDefault(item => !item.Display);

            selected = 0;
            editingPanel = false;
            for (int index = 0; index < devices.Length; index++)
            {
                var device = devices[index];
                var setup = profile.Speakers.GetValueOrDefault(device.Id) ?? DefaultSetup(index);
                var row = grid.Rows[grid.Rows.Add(setup.Enabled, index + 1, device.Label, setup.X, setup.Y,
                    setup.Z, panels[index]?.Spacing ?? setup.Width, setup.Gain, setup.Delay, "—")];
                row.Tag = device;
                row.Cells[2].ToolTipText = device.Name;
                if (device.Id == existing) selected = index + 1;
            }
            grid.CurrentCell = selected == 0 ? null : grid.Rows[selected - 1].Cells[2];
        }
        finally
        {
            refreshing = false;
        }
        UpdateRoom();
        UpdateControls();
    }

    private void SelectItem(int index)
    {
        if (index == 0)
        {
            SelectSource(selectedSourceId ?? trackedApps.FirstOrDefault()?.Id ?? "default");
            return;
        }
        if ((selected == index && selectedSourceId == null) || refreshing || !grid.EndEdit()) return;
        selected = index;
        selectedSourceId = null;
        if (panels[selected - 1] == null) editingPanel = false;
        if (grid.CurrentRow?.Index != index - 1) grid.CurrentCell = grid.Rows[index - 1].Cells[2];
        UpdateRoom();
        singleTest.Enabled = audio == null && index != 0;
    }

    private void SelectSource(string sourceId)
    {
        if ((selected == 0 && string.Equals(selectedSourceId, sourceId, StringComparison.OrdinalIgnoreCase)) ||
            refreshing || !grid.EndEdit())
            return;
        selected = 0;
        selectedSourceId = sourceId;
        editingPanel = false;
        grid.CurrentCell = null;
        UpdateRoom();
        singleTest.Enabled = false;
    }

    private void MoveItem(Vector3 point)
    {
        if (selected == 0)
        {
            MoveSource(selectedSourceId ?? "default", point);
            return;
        }
        if (testing || !grid.EndEdit()) return;
        decimal Metres(float value) => Math.Round((decimal)Math.Clamp(value, -20, 20), 2);
        var position = new SoundPosition(Metres(point.X), Metres(point.Y), Metres(point.Z));
        refreshing = true;
        try
        {
            var row = grid.Rows[selected - 1];
            row.Cells[3].Value = position.X;
            row.Cells[4].Value = position.Y;
            row.Cells[5].Value = position.Z;
            if (row.Cells[0].Value is true && !IsOriginal(devices[selected - 1]))
                effect.Checked = true;
        }
        finally { refreshing = false; }
        UpdateRoom(apply: true);
    }

    private void MoveSource(string sourceId, Vector3 point)
    {
        if (testing || !grid.EndEdit()) return;
        decimal Metres(float value) => Math.Round((decimal)Math.Clamp(value, -20, 20), 2);
        var position = new SoundPosition(Metres(point.X), Metres(point.Y), Metres(point.Z));
        refreshing = true;
        try
        {
            if (string.Equals(sourceId, "default", StringComparison.OrdinalIgnoreCase))
                music = position;
            else
                manualSourceOverrides[sourceId] = position;
            effect.Checked = true;
        }
        finally { refreshing = false; }
        UpdateRoom(apply: true);
    }

    private static Color ParseSourceColor(string? html)
    {
        if (!string.IsNullOrWhiteSpace(html))
        {
            try { return ColorTranslator.FromHtml(html); }
            catch (Exception) { }
        }
        return LayoutPlot.MusicColor;
    }

    private RoomSource[] BuildRoomSources(RoomSpeaker[] layout, out Dictionary<string, SourcePlacement?> placements)
    {
        placements = new Dictionary<string, SourcePlacement?>(StringComparer.OrdinalIgnoreCase);
        if (audio is { IsAppTracking: true } && trackedApps.Length > 0)
        {
            var candidates = layout.Select((item, index) =>
                new DisplayMatchCandidate(item.Setup.Id, devices[index].Label, devices[index].Display, item.Setup.Enabled, physical[index]))
                .ToArray();
            var list = new RoomSource[trackedApps.Length];
            for (int i = 0; i < trackedApps.Length; i++)
            {
                var app = trackedApps[i];
                string color = SourceColors[(int)(app.RootPid % (uint)SourceColors.Length)];
                int displayIdx = DisplayDiscovery.MatchGdiDisplay(app.GdiDeviceName, candidates, allDisplays);

                SoundPosition pos;
                bool autoTracked;
                bool orient;
                SpeakerSetup? anchor = null;

                if (manualSourceOverrides.TryGetValue(app.Id, out var manualPos))
                {
                    pos = manualPos;
                    autoTracked = false;
                    orient = true;
                }
                else if (displayIdx >= 0)
                {
                    anchor = layout[displayIdx].Setup;
                    pos = new SoundPosition(anchor.X, anchor.Y, anchor.Z);
                    autoTracked = true;
                    orient = true;
                }
                else
                {
                    pos = music;
                    autoTracked = false;
                    orient = false;
                }

                bool active = app.Peak >= 0.0001f && !app.Muted;
                list[i] = new RoomSource(app.Id, app.Name, pos, displayIdx >= 0 ? displayIdx + 1 : null, autoTracked, active, color);
                placements[app.Id] = effect.Checked ? new SourcePlacement(pos, orient, anchor) : null;
            }
            return list;
        }

        string defaultName = L.T("음원", "Source", "音源", "声源");
        placements["default"] = effect.Checked ? new SourcePlacement(music) : null;
        return [new RoomSource("default", defaultName, music, null, false, true, "#ffc777")];
    }

    private bool IsOriginal(Endpoint device) =>
        SelectedInput == InputMode.DefaultMirror && windowsDefault?.Id == device.Id;

    private void UpdateRoom(bool apply = false)
    {
        if (refreshing) return;
        var rows = ReadRows();
        var layout = rows.Select((row, index) => new RoomSpeaker(index + 1, row.Setup, IsOriginal(row.Device))).ToArray();
        var sources = BuildRoomSources(layout, out var placements);
        if (selected == 0 && !sources.Any(s => string.Equals(s.Id, selectedSourceId, StringComparison.OrdinalIgnoreCase)))
            selectedSourceId = sources[0].Id;

        if (apply)
        {
            audio?.UpdateLayout(rows.Select(row => row.Setup).ToArray(), effect.Checked ? music : null, placements);
        }
        plot.ShowLayout(layout.Where(item => item.Setup.Enabled || item.Original || item.Index == selected).ToArray(),
            sources, selected, selected == 0 ? selectedSourceId : null, effect.Checked);

        var speaker = selected == 0 ? null : layout[selected - 1];
        var activeSource = selected == 0
            ? sources.FirstOrDefault(s => string.Equals(s.Id, selectedSourceId, StringComparison.OrdinalIgnoreCase)) ?? sources[0]
            : null;
        var panel = speaker?.Setup.Panel;
        turnLabel.Text = panel == null ? L.T("모니터 선택", "Select a display", "画面を選択", "选择显示器") : L.F("#{0} 좌우 회전 °", "#{0} Yaw °", "#{0} 左右回転 °", "#{0} 水平旋转 °", selected);
        turnLabel.ForeColor = panel == null ? Muted : Foreground;
        turnSlider.Enabled = turnDegrees.Enabled = faceListener.Enabled = faceFront.Enabled = panel != null && !testing;
        turnSlider.Display((float)(panel?.Yaw ?? 0), speaker?.Original == true ? LayoutPlot.OriginalColor : Accent);
        updatingAngle = true;
        try { turnDegrees.Value = panel?.Yaw ?? 0; }
        finally { updatingAngle = false; }
        editPanel.Visible = panel != null;
        editPanel.Text = editingPanel ? L.T("위치 조절", "Position", "位置調整", "调整位置") : L.T("화면 설정", "Display", "画面設定", "屏幕设置");
        panelEditor.Visible = editingPanel && panel != null;
        coordinates.Visible = !editingPanel || panel == null;
        resetPosition.Visible = coordinates.Visible;
        selectedName.Text = speaker == null
            ? (!string.Equals(activeSource!.Id, "default", StringComparison.OrdinalIgnoreCase)
                ? activeSource.Name
                : L.T("음원 위치", "Source", "音源位置", "声源位置"))
            : L.F("스피커 #{0}", "Speaker #{0}", "スピーカー #{0}", "扬声器 #{0}", selected);
        selectedName.ForeColor = speaker == null
            ? ParseSourceColor(activeSource!.Color)
            : speaker.Original ? LayoutPlot.OriginalColor : Accent;
        if (panel != null && editingPanel) panelEditor.Display(panel);
        positionHint.Text = panel != null && editingPanel ? PanelSummary(panel)
            : speaker?.Original == true ? L.T("Windows 직접 출력 · 위치만 저장 (m)", "Windows output · Position only (m)", "Windows の直接出力 · 位置のみ保存 (m)", "Windows 直接输出 · 仅保存位置 (m)")
            : speaker?.Setup.Enabled == false ? L.T("사용이 꺼진 장치 · 위치만 저장 (m)", "Disabled · Position only (m)", "無効なデバイス · 位置のみ保存 (m)", "设备已禁用 · 仅保存位置 (m)")
            : speaker == null && !string.Equals(activeSource!.Id, "default", StringComparison.OrdinalIgnoreCase) ? (
                activeSource.AutoTracked && activeSource.DisplayIndex is int displayIdx
                    ? L.F("모니터 #{0} 화면 위치 자동 추적 (m)", "Tracking display #{0} (m)", "モニター #{0} の位置を自動追従 (m)", "自动追踪显示器 #{0} 位置 (m)", displayIdx)
                    : manualSourceOverrides.ContainsKey(activeSource.Id)
                        ? L.T("수동 지정 위치 (m)   ·   위치 초기화로 자동 추적 복귀", "Manual position (m) · Reset to resume tracking", "手動位置 (m) · リセットで自動追従に戻す", "手动位置 (m) · 重置以恢复自动追踪")
                        : L.T("창 없음 · 기본 음원 위치 사용 (m)", "No window · Using default source position (m)", "ウィンドウなし · 既定の音源位置を使用 (m)", "无窗口 · 使用默认声源位置 (m)"))
            : speaker == null ? L.T("음원 거리·좌표 (m)   ·   모니터 선택 → 화면 설정", "Source position (m) · Select a monitor → Display", "音源位置 (m) · モニターを選択 → 画面設定", "声源位置 (m) · 选择显示器 → 屏幕设置")
            : effect.Checked ? L.T("청취 위치 기준 (m)   ·   오른쪽, 앞, 위가 + 방향", "From listener (m) · Positive axes point right, forward, up", "聴取位置基準 (m) · 右、前、上が正方向", "以听者为中心 (m) · 右、前、上为正方向")
            : L.T("이동하면 위치 효과가 켜집니다. 단위는 m입니다.", "Move to enable the position effect. Units in meters.", "移動すると位置効果が有効になります。単位は m です。", "移动即可启用位置效果。单位为米。");
        selectMusic.Visible = selected != 0;
        coordinates.Display(speaker?.Setup.Center ?? activeSource!.Position.Center, selectedName.ForeColor);
        int count = layout.Count(item => item.Setup.Enabled && !item.Original);
        string targets = SelectedInput == InputMode.DefaultMirror ? L.F("추가 출력 {0}개", "Extra outputs: {0}", "追加出力 {0} 台", "附加输出 {0} 个", count) : L.F("출력 {0}개", "Outputs: {0}", "出力 {0} 台", "输出 {0} 个", count);
        summary.Text = L.F("{0}    ·    폭 m  /  지연 ms  /  레벨 dBFS", "{0}   ·   Width m  /  Delay ms  /  Level dBFS", "{0}   ·   幅 m  /  遅延 ms  /  レベル dBFS", "{0}   ·   宽度 m  /  延迟 ms  /  电平 dBFS", targets);
        foreach (var item in layout)
        {
            var row = grid.Rows[item.Index - 1];
            row.Cells[1].Style.ForeColor = item.Original ? LayoutPlot.OriginalColor : item.Setup.Enabled ? Accent : Muted;
            if (item.Original) row.Cells[9].Value = L.T("원본", "Main", "既定", "原始");
            else if (Equals(row.Cells[9].Value, L.T("원본", "Main", "既定", "原始"))) row.Cells[9].Value = "—";
        }
    }

    private string PanelSummary(DisplayPanel panel)
    {
        var info = physical[selected - 1];
        string size = panel.AutoSize ? info is { Width: > 0, Height: > 0 } ? "EDID" : L.T("추정", "Estimated", "推定", "估算") : L.T("수동", "Manual", "手動", "手动");
        string rotation = panel.AutoRotation && info != null ? "Windows" : L.T("수동", "Manual", "手動", "手动");
        string placement = panel.Spread == 0.8m && panel.Bottom == 0.08m ? L.T("스피커 위치 추정", "Estimated speakers", "スピーカー位置は推定", "估算扬声器位置") : L.T("스피커 위치 수동", "Manual speakers", "スピーカー位置は手動", "手动设置扬声器位置");
        return L.F("크기 {0}  ·  회전 {1}  ·  {2}", "Size {0}  ·  Rotation {1}  ·  {2}", "サイズ {0}  ·  回転 {1}  ·  {2}", "尺寸 {0}  ·  旋转 {1}  ·  {2}", size, rotation, placement);
    }

    private void UpdateControls()
    {
        if (refreshing) return;
        bool mirror = SelectedInput == InputMode.DefaultMirror;
        bool wav = SelectedInput == InputMode.Wav;
        bool playing = audio != null;
        bool simultaneous = outputMode.SelectedIndex == 1;
        capture.Visible = SelectedInput == InputMode.SystemAudio;
        file.Visible = browse.Visible = wav;
        defaultSource.Visible = mirror;
        defaultSource.Text = windowsDefault?.Name ?? L.T("Windows 기본 재생 장치를 찾을 수 없습니다.", "No default Windows output found.", "Windows の既定の再生デバイスが見つかりません。", "找不到 Windows 默认播放设备。");
        mode.Enabled = capture.Enabled = browse.Enabled = latency.Enabled = raw.Enabled = !playing;
        outputMode.Enabled = !playing && !mirror;
        raw.Visible = mirror;
        compensateSource.Visible = mirror;
        compensateSource.Enabled = !playing;
        expand.Visible = !simultaneous && !mirror;
        expand.Enabled = !playing;
        appTracking.Visible = SelectedInput == InputMode.SystemAudio;
        appTracking.Enabled = !playing && ProcessLoopbackCapture.IsSupported;
        grid.Columns[0].ReadOnly = playing;
        for (int column = 6; column <= 8; column++) grid.Columns[column].ReadOnly = testing;
        refresh.Enabled = language.Enabled = !playing;
        checkUpdate.Enabled = !checkingUpdate && !testing;
        coordinates.Enabled = panelEditor.Enabled = effect.Enabled = resetPosition.Enabled = !testing;
        var rows = ReadRows();
        int enabled = rows.Count(row => row.Setup.Enabled);
        start.Enabled = !playing && (mirror
            ? windowsDefault != null && rows.Any(row => row.Setup.Enabled && row.Device.Id != windowsDefault.Id)
            : enabled > 0);
        sceneTest.Enabled = !playing && enabled > 1;
        simultaneousTest.Enabled = !playing && enabled > 1;
        singleTest.Enabled = !playing && selected != 0;
        stop.Enabled = playing;
        if (mirror)
        {
            hint.Text = L.T("기본 장치는 Windows가 직접 재생합니다. 체크한 추가 장치에 같은 소리와 위치 효과를 보냅니다.", "Windows plays the original. Checked outputs receive a copy with optional positioning.", "既定のデバイスは Windows が直接再生します。選択した追加出力に音声と位置効果を送ります。", "Windows 直接播放原始声音。选中的其他设备将收到相同的声音和位置效果。");
        }
        else if (wav)
        {
            hint.Text = L.T("PCM·float WAV 파일을 선택하세요. 여러 채널이 들어 있으면 채널 위치대로 출력합니다.", "Choose a PCM or floating-point WAV. Multichannel audio follows its channel layout.", "PCM または浮動小数点 WAV を選択してください。マルチチャンネル音声は配置に応じて出力します。", "请选择 PCM 或浮点 WAV 文件。多声道音频按声道位置输出。");
        }
        else
        {
            var input = capture.SelectedItem as Endpoint;
            bool overlap = input != null && rows.Any(row => row.Device.Id == input.Id && row.Setup.Enabled);
            hint.Text = input == null ? L.T("모니터 출력과 별개의 Windows 재생 장치를 선택하세요.", "Select a Windows playback device separate from the monitor outputs.", "モニター出力とは別の再生デバイスを選択してください。", "请选择独立于显示器输出的 Windows 播放设备。")
                : overlap ? L.T("선택한 입력 장치가 출력 목록에도 있습니다. 해당 출력의 체크를 해제하세요.", "The input is also an output. Uncheck that output.", "入力デバイスが出力にも選択されています。出力のチェックを外してください。", "输入设备也被选作输出，请取消勾选该输出。")
                : appTracking.Checked ? L.T("플레이어나 브라우저를 위 장치로 보내면 앱 창의 모니터 위치마다 음원이 분리됩니다.", "Send apps to the device above to track each window's monitor as a 3D source.", "プレーヤーやブラウザを上のデバイスに出力すると、画面位置ごとに音源を配置します。", "将播放器或浏览器输出到上方设备后，将按各应用所在屏幕追踪 3D 声源。")
                : L.T("게임이나 플레이어의 Windows 출력을 위 장치로 지정하면 이 앱이 소리를 받습니다.", "In Windows, set the game or player to use the device above.", "Windows でゲームやプレーヤーの出力を上のデバイスに指定してください。", "请在 Windows 中将游戏或播放器的输出设为上方设备。");
        }
    }

    private void Play(PlaybackTest test = PlaybackTest.None)
    {
        if (audio != null || !grid.EndEdit()) return;
        var rows = ReadRows();
        var speakers = test == PlaybackTest.Device
            ? rows.Where(row => row.Device.Id == (grid.CurrentRow?.Tag as Endpoint)?.Id).ToArray()
            : rows.Where(row => row.Setup.Enabled).ToArray();
        bool isTest = test != PlaybackTest.None;
        bool simultaneous = outputMode.SelectedIndex == 1;
        bool live = !isTest && SelectedInput != InputMode.Wav;
        bool mirror = live && SelectedInput == InputMode.DefaultMirror;
        bool endpointMix = mirror || (SelectedInput == InputMode.DefaultMirror &&
            test is PlaybackTest.Device or PlaybackTest.Simultaneous);
        if (mirror)
        {
            windowsDefault = Endpoint.GetDefault();
            UpdateControls();
            UpdateRoom();
        }
        var input = mirror ? windowsDefault : live ? capture.SelectedItem as Endpoint : null;
        if (live && input == null) throw new InvalidOperationException(L.T("소리를 받을 장치를 선택하세요.", "Select an input device.", "入力デバイスを選択してください。", "请选择输入设备。"));
        bool trackApps = live && SelectedInput == InputMode.SystemAudio && appTracking.Checked && ProcessLoopbackCapture.IsSupported;
        audio = AudioSession.Start(input, isTest || live || string.IsNullOrWhiteSpace(file.Text) ? null : file.Text,
            speakers, (int)latency.Value, expand.Checked, simultaneous ? OutputMode.Simultaneous : OutputMode.Spatial,
            test, mirrorDefault: mirror, raw: endpointMix && raw.Checked, endpointMix: endpointMix,
            compensateSource: mirror && compensateSource.Checked, position: effect.Checked ? music : null,
            appTracking: trackApps);
        if (trackApps)
        {
            appTracker?.Dispose();
            appTracker = new AppDisplayTracker(input!.Id);
            trackedApps = [];
            manualSourceOverrides.Clear();
            lastAppPoll = 0;
            pollingApps = false;
        }
        testing = isTest;
        if (testing) UpdateRoom();
        activeMirrorInput = mirror ? input!.Id : null;
        lastDefaultCheck = Environment.TickCount64;
        audio.StatusChanged += (session, message, ended) =>
        {
            if (audio != session) return;
            if (ended && activeMirrorInput != null)
            {
                try { if (FollowDefaultOutput()) return; }
                catch (Exception rebindError)
                {
                    End(rebindError.Message, true);
                    return;
                }
            }
            bool error = message != L.PlaybackCompleted;
            if (ended) End(message, error);
            else ShowStatus(message, error);
        };
        if (live)
        {
            ShowLiveStatus(audio);
        }
        else
        {
            string activity = test switch
            {
                PlaybackTest.Device => L.T("장치 테스트 중", "Testing device", "デバイスをテスト中", "正在测试设备"),
                PlaybackTest.Spatial => L.T("공간 테스트 중", "Testing spatial audio", "空間テスト中", "正在测试空间音频"),
                PlaybackTest.Simultaneous => L.T("동시 테스트 중", "Testing all outputs", "同時テスト中", "正在同时测试输出"),
                _ => L.T("WAV 재생 중", "Playing WAV", "WAV 再生中", "正在播放 WAV") + "  ·  " + (simultaneous ? L.T("동시 출력", "Simultaneous", "同時出力", "同时输出") : L.T("공간 분배", "Spatial", "空間分配", "空间分配"))
            };
            string rawStatus = endpointMix && raw.Checked ? $" · RAW {audio.RawOutputCount}/{audio.OutputCount}" : "";
            ShowStatus(audio.Warnings.Count > 0 ? string.Join("  ", audio.Warnings)
                : L.F("{0}   ·   {1}   ·   출력 {2}개{3}", "{0}   ·   {1}   ·   Outputs: {2}{3}", "{0}   ·   {1}   ·   出力 {2} 台{3}", "{0}   ·   {1}   ·   输出 {2} 个{3}", activity, audio.Format, audio.OutputCount, rawStatus), audio.Warnings.Count > 0);
        }
        UpdateControls();
        meterTimer.Start();
    }

    private void End(string message, bool error = false)
    {
        meterTimer.Stop();
        var session = audio;
        audio = null;
        var tracker = appTracker;
        appTracker = null;
        bool hadTrackedApps = trackedApps.Length > 0;
        trackedApps = [];
        manualSourceOverrides.Clear();
        pollingApps = false;
        if (selected == 0) selectedSourceId = "default";
        bool wasTesting = testing;
        testing = false;
        if (wasTesting || hadTrackedApps) UpdateRoom();
        activeMirrorInput = null;
        tracker?.Dispose();
        session?.Dispose();
        UpdateMeters();
        UpdateControls();
        ShowStatus(message, error);
    }

    private void UpdateMeters()
    {
        if (audio is { IsLive: true } session)
        {
            try
            {
                if (activeMirrorInput != null && Environment.TickCount64 - lastDefaultCheck >= 1000)
                {
                    lastDefaultCheck = Environment.TickCount64;
                    if (FollowDefaultOutput()) return;
                }
                if (session.IsAppTracking && appTracker != null && !pollingApps &&
                    (lastAppPoll == 0 || Environment.TickCount64 - lastAppPoll >= 320))
                {
                    pollingApps = true;
                    lastAppPoll = Environment.TickCount64;
                    var tracker = appTracker;
                    Task.Run(() => tracker.Poll()).ContinueWith(task =>
                    {
                        if (IsDisposed || !IsHandleCreated) return;
                        try { BeginInvoke(() => ApplyAppPoll(session, task)); }
                        catch (InvalidOperationException) { }
                    }, TaskScheduler.Default);
                }
                if (session.UpdateLiveOutputs()) ShowLiveStatus(session);
            }
            catch (Exception error)
            {
                End(error.Message, true);
                return;
            }
        }

        foreach (DataGridViewRow row in grid.Rows)
        {
            if (row.Tag is not Endpoint endpoint) continue;
            float peak = audio?.Peak(endpoint.Id) ?? 0;
            string label = !testing && IsOriginal(endpoint) ? L.T("원본", "Main", "既定", "原始") : peak < 0.00001f ? "—" : $"{20 * MathF.Log10(peak):0}";
            if (!Equals(row.Cells[9].Value, label)) row.Cells[9].Value = label;
        }
    }

    private void ApplyAppPoll(AudioSession session, Task<TrackedApp[]> task)
    {
        pollingApps = false;
        if (IsDisposed || audio != session || task.IsFaulted) return;
        var next = task.Result;
        bool changed = TrackedAppsChanged(trackedApps, next) || session.TrackedAppCount != next.Length;
        trackedApps = next;

        var rows = ReadRows();
        var layout = rows.Select((row, index) => new RoomSpeaker(index + 1, row.Setup, IsOriginal(row.Device))).ToArray();
        BuildRoomSources(layout, out var placements);
        session.SyncTrackedApps(next, placements, effect.Checked);

        if (changed)
        {
            UpdateRoom();
            ShowLiveStatus(session);
        }
    }

    private static bool TrackedAppsChanged(TrackedApp[] previous, TrackedApp[] next)
    {
        if (previous.Length != next.Length) return true;
        for (int i = 0; i < previous.Length; i++)
        {
            var a = previous[i];
            var b = next[i];
            bool aActive = a.Peak >= 0.0001f && !a.Muted;
            bool bActive = b.Peak >= 0.0001f && !b.Muted;
            if (a.RootPid != b.RootPid ||
                !string.Equals(a.GdiDeviceName, b.GdiDeviceName, StringComparison.OrdinalIgnoreCase) ||
                aActive != bActive)
            {
                return true;
            }
        }
        return false;
    }

    private bool FollowDefaultOutput()
    {
        windowsDefault = Endpoint.GetDefault();
        if (windowsDefault?.Id == activeMirrorInput) return false;
        if (windowsDefault == null)
        {
            End(L.T("Windows 기본 재생 장치를 찾을 수 없어 정지했습니다.", "Stopped. No default Windows output found.", "既定の出力が見つからないため停止しました。", "找不到 Windows 默认输出，已停止。"), true);
        }
        else
        {
            End(L.T("Windows 기본 소리 장치가 바뀌었습니다.", "Windows default output changed.", "Windows の既定の出力が変わりました。", "Windows 默认输出已更改。"));
            Play();
        }
        return true;
    }

    private void ShowLiveStatus(AudioSession session)
    {
        bool mirror = activeMirrorInput != null;
        string output = mirror ? L.T("기본 출력 복제", "Mirror default", "既定の出力を複製", "复制默认输出") : outputMode.SelectedIndex == 1 ? L.T("동시 출력", "Simultaneous", "同時出力", "同时输出") : L.T("공간 분배", "Spatial", "空間分配", "空间分配");
        string rawOutput = mirror && raw.Checked && session.OutputCount > 0
            ? $" · RAW {session.RawOutputCount}/{session.OutputCount}" : "";
        float gain = session.SourceGain;
        string compensation = gain > 1 ? L.F(" · 원본 보정 +{0:0.#} dB", " · Compensation +{0:0.#} dB", " · 原音補正 +{0:0.#} dB", " · 原始音量补偿 +{0:0.#} dB", 20 * MathF.Log10(gain)) : "";
        string tracking = session.IsAppTracking
            ? L.F(" · 앱별 추적 ({0}개)", " · Per-app ({0})", " · アプリ別追従 ({0})", " · 按应用追踪 ({0})", session.TrackedAppCount)
            : "";
        string waiting = mirror ? L.T("추가 출력 닫힘", "Extra outputs closed", "追加出力を停止", "其他输出已关闭") : L.T("모니터 출력 닫힘", "Display outputs closed", "モニター出力を停止", "显示器输出已关闭");
        string message = session.OutputCount == 0
            ? L.F("입력 대기 중 · {0} · {1}개 선택{2}", "Waiting for input · {0} · Selected: {1}{2}", "入力待ち · {0} · {1} 台選択{2}", "等待输入 · {0} · 已选 {1} 个{2}", waiting, session.SelectedOutputCount, tracking)
            : L.F("시스템 오디오 재생 중 · {0} · {1} · 출력 {2}개{3}{4}{5}", "Playing system audio · {0} · {1} · Outputs: {2}{3}{4}{5}", "システム音声を再生中 · {0} · {1} · 出力 {2} 台{3}{4}{5}", "正在播放系统音频 · {0} · {1} · 输出 {2} 个{3}{4}{5}", output, session.Format, session.OutputCount, compensation, rawOutput, tracking);
        ShowStatus(session.Warnings.Count > 0 ? string.Join("  ", session.Warnings) : message,
            session.Warnings.Count > 0);
    }

    private (Endpoint Device, SpeakerSetup Setup)[] ReadRows() =>
        grid.Rows.Cast<DataGridViewRow>().Where(row => row.Tag is Endpoint).Select(row =>
        {
            var endpoint = (Endpoint)row.Tag!;
            decimal Number(int column) => TryNumber(row.Cells[column].Value, column, out var value) ? value : 0;
            return (endpoint, new SpeakerSetup(endpoint.Id, row.Cells[0].Value is true,
                Number(3), Number(4), Number(5), Number(6), Number(7), Number(8), panels[row.Index]));
        }).ToArray();

    private void RememberLayout()
    {
        foreach (var row in ReadRows()) profile.Speakers[row.Device.Id] = row.Setup;
    }

    private void SaveProfile()
    {
        if (!grid.EndEdit()) return;
        CaptureSettings();
        profile.Save();
        ShowStatus(audio == null ? L.T("배치를 저장했습니다.", "Layout saved.", "配置を保存しました。", "已保存布局。") : L.T("배치를 저장했습니다. 재생 중입니다.", "Layout saved. Playback continues.", "配置を保存しました。再生中です。", "已保存布局，继续播放。"));
    }

    private async Task CheckForUpdatesAsync()
    {
        if (checkingUpdate) return;
        checkingUpdate = true;
        UpdateControls();
        updateCancel?.Cancel();
        updateCancel?.Dispose();
        var cts = updateCancel = new CancellationTokenSource();
        try
        {
            ShowStatus(L.T("업데이트를 확인하는 중...", "Checking for updates...", "アップデートを確認中...", "正在检查更新..."));
            var latest = await AppUpdater.CheckLatestAsync(cts.Token);
            if (IsDisposed || cts.IsCancellationRequested) return;

            if (latest == null || latest.Version <= AppUpdater.CurrentVersion)
            {
                ShowStatus(L.F("최신 버전 (v{0})을 사용 중입니다.", "You are on the latest version (v{0}).",
                    "最新バージョン (v{0}) を使用しています。", "当前已是最新版本 (v{0})。", AppUpdater.CurrentVersion));
                return;
            }

            if (AppUpdater.IsInstalledCopy() && AppUpdater.IsAllowedDownloadUrl(latest.InstallerUrl))
            {
                string prompt = L.F(
                    "새 버전 v{0}이(가) 있습니다 (현재 v{1}).\n\nSHA-256 검증 후 기존 설정(배치·언어)을 유지한 채 설치형 업데이트를 진행하고 앱을 다시 시작할까요?",
                    "A new version v{0} is available (current v{1}).\n\nDownload and verify via SHA-256, update your installation while keeping your layout and language, and relaunch?",
                    "新しいバージョン v{0} があります（現在 v{1}）。\n\nSHA-256 で検証したうえで設定（配置・言語）を保持したままアップデートし、アプリを再起動しますか？",
                    "发现新版本 v{0}（当前 v{1}）。\n\n是否下载并通过 SHA-256 校验后保留布局和语言设置直接更新并重启应用？",
                    latest.Version, AppUpdater.CurrentVersion);
                if (MessageBox.Show(this, prompt, "Monitor Surround", MessageBoxButtons.YesNo, MessageBoxIcon.Information) != DialogResult.Yes)
                {
                    ShowStatus(L.F("새 버전 v{0} 업데이트가 가능합니다.", "Update v{0} is available.",
                        "新しいバージョン v{0} に更新できます。", "有新版本 v{0} 可供更新。", latest.Version));
                    return;
                }

                var progress = new Progress<int>(percent =>
                {
                    if (!IsDisposed)
                        ShowStatus(L.F("v{0} 업데이트 다운로드 중... {1}%", "Downloading update v{0}... {1}%",
                            "アップデート v{0} をダウンロード中... {1}%", "正在下载更新 v{0}... {1}%", latest.Version, percent));
                });
                string installerPath = await AppUpdater.DownloadVerifiedInstallerAsync(latest, progress, cts.Token);
                if (IsDisposed || cts.IsCancellationRequested) return;

                if (audio != null)
                    End(L.T("업데이트를 위해 재생을 멈췄습니다.", "Stopped playback for update.",
                        "アップデートのため再生を停止しました。", "已停止播放以进行更新。"));
                AppUpdater.LaunchInstallerUpdate(installerPath, silentAndRelaunch: true);
                Close();
                return;
            }

            string portablePrompt = L.F(
                "새 버전 v{0}이(가) 출시되었습니다 (현재 v{1}).\n\n포터블 버전은 GitHub 릴리스 페이지에서 새 ZIP 파일을 받아 덮어써야 합니다. 지금 페이지를 열까요?",
                "A new version v{0} is available (current v{1}).\n\nFor the portable edition, download the updated ZIP from the GitHub release page. Open it now?",
                "新しいバージョン v{0} が公開されています（現在 v{1}）。\n\nポータブル版は GitHub リリースページから新しい ZIP をダウンロードしてください。ページを開きますか？",
                "已发布新版本 v{0}（当前 v{1}）。\n\n便携版请前往 GitHub 发布页下载新版 ZIP 压缩包。是否立即打开？",
                latest.Version, AppUpdater.CurrentVersion);
            if (MessageBox.Show(this, portablePrompt, "Monitor Surround", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                Process.Start(new ProcessStartInfo(latest.ReleaseUrl) { UseShellExecute = true });
            ShowStatus(L.F("새 버전 v{0} 업데이트가 가능합니다.", "Update v{0} is available.",
                "新しいバージョン v{0} に更新できます。", "有新版本 v{0} 可供更新。", latest.Version));
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception error)
        {
            if (!IsDisposed) ShowStatus(error.Message, true);
        }
        finally
        {
            checkingUpdate = false;
            if (!IsDisposed) UpdateControls();
        }
    }

    private void SwitchLanguage()
    {
        try
        {
            if (audio != null || language.SelectedIndex < 0 || !grid.EndEdit()) return;
            var code = L.Codes[language.SelectedIndex];
            if (code == L.Code) return;
            CaptureSettings();
            L.Save(code);
            Resume = new(profile, WindowState == FormWindowState.Normal ? Bounds : RestoreBounds,
                WindowState == FormWindowState.Maximized, selected > 0 ? devices[selected - 1].Id : null);
            Close();
        }
        finally
        {
            if (Resume == null) language.SelectedIndex = Array.IndexOf(L.Codes, L.Code);
        }
    }

    private void CaptureSettings()
    {
        RememberLayout();
        profile.InputId = (capture.SelectedItem as Endpoint)?.Id;
        profile.Input = SelectedInput;
        profile.WavMode = SelectedInput == InputMode.Wav;
        profile.Simultaneous = selectedSimultaneous;
        profile.Raw = raw.Checked;
        profile.CompensateSource = compensateSource.Checked;
        profile.Music = music;
        profile.PositionEffect = effect.Checked;
        profile.WavPath = file.Text;
        profile.Expand = expand.Checked;
        profile.AppDisplayTracking = appTracking.Checked;
        profile.Latency = systemLatency;
        profile.MirrorLatency = mirrorLatency;
    }

    private void Try(Action action)
    {
        try { action(); }
        catch (Exception error) { ShowStatus(error.Message, true); }
    }

    private void ShowStatus(string message, bool error = false)
    {
        status.Text = message;
        status.ForeColor = error ? Warning : Foreground;
    }

    private static (decimal Min, decimal Max) Range(int column) => column switch
    {
        6 => (0, 5),
        7 => (-30, 0),
        8 => (0, 200),
        _ => (-20, 20)
    };

    private static bool TryNumber(object? input, int column, out decimal value)
    {
        var (min, max) = Range(column);
        return decimal.TryParse(input?.ToString(), NumberStyles.Float, CultureInfo.CurrentCulture, out value)
            && value >= min && value <= max;
    }

    private static DataGridViewTextBoxColumn Column(string header, int width, bool readOnly = false) => new()
    {
        HeaderText = header, Width = width, ReadOnly = readOnly, SortMode = DataGridViewColumnSortMode.NotSortable
    };

    private static TableLayoutPanel Card(int columns, int rows) => new()
    {
        Dock = DockStyle.Fill, ColumnCount = columns, RowCount = rows, Margin = new(0, 0, 0, 8),
        Padding = new(12, 6, 12, 6), BackColor = Surface
    };

    private static FlowLayoutPanel Row(params Control[] controls)
    {
        var panel = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        panel.Controls.AddRange(controls);
        foreach (Control control in controls)
            if (control is Label) control.Margin = new(0, 9, 6, 0);
        return panel;
    }

    private Label Title(string text)
    {
        var label = TextLabel(text, Foreground);
        label.Font = new Font(Font.FontFamily, 13, FontStyle.Bold);
        return label;
    }

    private static Label TextLabel(string text, Color color) => new()
    {
        Text = text, ForeColor = color, Dock = DockStyle.Fill, AutoSize = true, TextAlign = ContentAlignment.MiddleLeft,
        Margin = Padding.Empty
    };

    private static ComboBox MakeCombo(string name) => new()
    {
        DropDownStyle = ComboBoxStyle.DropDownList, BackColor = Surface, ForeColor = Foreground,
        FlatStyle = FlatStyle.Flat, Dock = DockStyle.Fill, Margin = new(0, 2, 10, 0), AccessibleName = name
    };

    internal static Button Button(string text, bool primary = false)
    {
        var button = new StudioButton
        {
            Text = text, AutoSize = true, MinimumSize = new(0, 28), Padding = new(9, 0, 9, 0),
            Margin = new(0, 3, 7, 0), UseVisualStyleBackColor = false, FlatStyle = FlatStyle.Flat,
            BackColor = primary ? Accent : Background, ForeColor = primary ? Background : Foreground
        };
        button.FlatAppearance.BorderColor = primary ? Accent : Border;
        return button;
    }

    private sealed class StudioButton : Button
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            if (Enabled)
            {
                base.OnPaint(e);
                return;
            }
            e.Graphics.Clear(Background);
            using var outline = new Pen(Border);
            e.Graphics.DrawRectangle(outline, 0, 0, Width - 1, Height - 1);
            TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, Color.FromArgb(117, 137, 157),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }
}

internal sealed class Profile
{
    private static readonly string Path = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MonitorSurround", "layout.json");
    public Dictionary<string, SpeakerSetup> Speakers { get; set; } = [];
    public string? InputId { get; set; }
    public InputMode? Input { get; set; }
    public bool WavMode { get; set; }
    public bool Raw { get; set; }
    public bool CompensateSource { get; set; } = true;
    public SoundPosition? Music { get; set; }
    public bool PositionEffect { get; set; }
    public bool Simultaneous { get; set; }
    public string? WavPath { get; set; }
    public bool Expand { get; set; } = true;
    public bool AppDisplayTracking { get; set; }
    public int Latency { get; set; } = 65;
    public int? MirrorLatency { get; set; }

    public static Profile Load(out string? error)
    {
        error = null;
        try
        {
            var profile = File.Exists(Path) ? JsonSerializer.Deserialize<Profile>(File.ReadAllText(Path)) ?? new()
                : new() { Input = InputMode.DefaultMirror };
            profile.Speakers ??= [];
            return profile;
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException or JsonException)
        {
            error = L.F("저장한 배치를 읽을 수 없습니다. {0}", "Cannot read the saved layout. {0}", "保存した配置を読み込めません。{0}", "无法读取已保存的布局。{0}", failure.Message);
            return new();
        }
    }

    public void Save()
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
        var temporary = Path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(this,
                new JsonSerializerOptions { WriteIndented = true, IgnoreReadOnlyProperties = true }));
            File.Move(temporary, Path, true);
        }
        finally
        {
            File.Delete(temporary);
        }
    }
}
