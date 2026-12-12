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
    private readonly ComboBox mode = MakeCombo("입력 방식");
    private readonly ComboBox outputMode = MakeCombo("출력 방식");
    private readonly ComboBox capture = MakeCombo("소리를 받을 장치");
    private readonly CheckBox expand = new() { Text = "스테레오 서라운드 확장", AutoSize = true, Margin = new(0, 9, 12, 0) };
    private readonly CheckBox raw = new() { Text = "RAW · 효과 우회", AutoSize = true, Margin = new(0, 9, 12, 0) };
    private readonly CheckBox compensateSource = new() { Text = "원본 볼륨 보정", AutoSize = true, Margin = new(0, 9, 12, 0) };
    private readonly NumericUpDown latency = new() { Minimum = 30, Maximum = 200, Value = 65, Width = 60, BackColor = Surface, ForeColor = Foreground, Margin = new(0, 6, 0, 0), AccessibleName = "버퍼 밀리초" };
    private readonly TextBox file = new() { ReadOnly = true, BorderStyle = BorderStyle.FixedSingle, BackColor = Surface, ForeColor = Foreground, Dock = DockStyle.Fill, AccessibleName = "WAV 파일" };
    private readonly Button browse = Button("파일 열기");
    private readonly Button refresh = Button("다시 검색");
    private readonly Button singleTest = Button("장치 테스트");
    private readonly Button sceneTest = Button("공간 테스트");
    private readonly Button simultaneousTest = Button("동시 테스트");
    private readonly Button save = Button("배치 저장");
    private readonly Button start = Button("재생 시작", true);
    private readonly Button stop = Button("정지");
    private readonly Button settings = Button("Windows 소리 설정");
    private readonly Label summary = TextLabel("", Muted);
    private readonly Label defaultSource = TextLabel("", Foreground);
    private readonly Label hint = TextLabel("", Muted);
    private readonly Label status = TextLabel("대기 중", Foreground);
    private readonly DataGridView grid = new();
    private readonly LayoutPlot plot = new();
    private readonly PositionEditor coordinates = new();
    private readonly DisplayEditor panelEditor = new();
    private readonly Button editPanel = Button("화면 설정");
    private DisplayPanel?[] panels = [];
    private DisplayInfo?[] physical = [];
    private bool editingPanel;
    private readonly CheckBox effect = new() { Text = "위치 효과", AutoSize = true, Margin = new(6, 8, 18, 0) };
    private readonly Button orbit = Button("입체");
    private readonly Button topView = Button("평면");
    private readonly Button frontView = Button("정면");
    private readonly Label turnLabel = TextLabel("좌우 회전", Muted);
    private readonly PositionEditor.AdjustmentSlider turnSlider = new(180, linear: true)
    {
        AccessibleName = "모니터 좌우 회전", Dock = DockStyle.Fill, Margin = new(8, 0, 8, 0)
    };
    private readonly NumericUpDown turnDegrees = new()
    {
        AccessibleName = "모니터 회전 각도", Minimum = -180, Maximum = 180, DecimalPlaces = 1,
        Width = 102, TextAlign = HorizontalAlignment.Right, BackColor = Background, ForeColor = Foreground,
        Anchor = AnchorStyles.Left, Margin = new(0, 0, 8, 0)
    };
    private readonly Button faceListener = Button("청취자 방향");
    private readonly Button faceFront = Button("0°");
    private bool updatingAngle;
    private readonly Button selectMusic = Button("음원");
    private readonly Button resetPosition = Button("위치 초기화");
    private readonly Label selectedName = TextLabel("", Foreground);
    private readonly Label positionHint = TextLabel("", Muted);
    private SoundPosition music;
    private int selected;
    private bool testing;
    private readonly System.Windows.Forms.Timer meterTimer = new() { Interval = 80 };
    private readonly Profile profile;
    private Endpoint[] devices = [];
    private Endpoint? windowsDefault;
    private AudioSession? audio;
    private string? activeMirrorInput;
    private long lastDefaultCheck;
    private bool selectedSimultaneous;
    private bool refreshing;
    private InputMode SelectedInput => (InputMode)mode.SelectedIndex;

    public MainForm()
    {
        Text = "Monitor Surround";
        using var iconStream = typeof(MainForm).Assembly.GetManifestResourceStream("MonitorSurround.ico")!;
        Icon = new Icon(iconStream, 64, 64);
        AccessibleName = Text;
        BackColor = Background;
        ForeColor = Foreground;
        Font = new Font("Malgun Gothic", 9.5f);
        AutoScaleMode = AutoScaleMode.Dpi;
        MinimumSize = new Size(1130, 748);
        ClientSize = new Size(1340, 855);
        StartPosition = FormStartPosition.CenterScreen;
        profile = Profile.Load(out string? profileError);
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

        mode.Items.AddRange(["시스템 오디오", "WAV 파일", "기본 출력 복제"]);
        InputMode initialMode = profile.Input ?? (profile.WavMode ? InputMode.Wav : InputMode.SystemAudio);
        mode.SelectedIndex = Enum.IsDefined(initialMode) ? (int)initialMode : (int)InputMode.DefaultMirror;
        outputMode.Items.AddRange(["공간 분배", "동시 출력"]);
        selectedSimultaneous = profile.Simultaneous;
        outputMode.SelectedIndex = SelectedInput == InputMode.DefaultMirror || selectedSimultaneous ? 1 : 0;
        file.Text = profile.WavPath ?? "";
        expand.Checked = profile.Expand;
        raw.Checked = profile.Raw;
        compensateSource.Checked = profile.CompensateSource;
        latency.Value = Math.Clamp(profile.Latency, 30, 200);

        mode.SelectedIndexChanged += (_, _) => Try(() =>
        {
            if (SelectedInput == InputMode.DefaultMirror) windowsDefault = Endpoint.GetDefault();
            outputMode.SelectedIndex = SelectedInput == InputMode.DefaultMirror || selectedSimultaneous ? 1 : 0;
            UpdateControls();
            UpdateRoom();
        });
        outputMode.SelectedIndexChanged += (_, _) =>
        {
            if (SelectedInput != InputMode.DefaultMirror) selectedSimultaneous = outputMode.SelectedIndex == 1;
            UpdateControls();
        };
        capture.SelectedIndexChanged += (_, _) => UpdateControls();
        browse.Click += (_, _) =>
        {
            using var picker = new OpenFileDialog { Filter = "WAV 오디오 (*.wav)|*.wav", Title = "재생할 WAV 파일 선택" };
            if (picker.ShowDialog(this) == DialogResult.OK)
            {
                file.Text = picker.FileName;
                UpdateControls();
            }
        };
        settings.Click += (_, _) => Try(() => Process.Start(new ProcessStartInfo("ms-settings:sound") { UseShellExecute = true }));
        refresh.Click += (_, _) => Try(() =>
        {
            RefreshDevices();
            ShowStatus($"출력 장치 {devices.Length}개를 찾았습니다.");
        });
        save.Click += (_, _) => Try(SaveProfile);
        start.Click += (_, _) => Try(() => Play());
        stop.Click += (_, _) => End("정지했습니다.");
        singleTest.Click += (_, _) => Try(() => Play(PlaybackTest.Device));
        sceneTest.Click += (_, _) => Try(() => Play(PlaybackTest.Spatial));
        simultaneousTest.Click += (_, _) => Try(() => Play(PlaybackTest.Simultaneous));
        meterTimer.Tick += (_, _) => UpdateMeters();
        plot.ItemSelected += SelectItem;
        plot.RendererFailed += message => ShowStatus(message, true);
        plot.Moved += MoveItem;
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
        coordinates.Moved += MoveItem;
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
        selectMusic.Click += (_, _) => SelectItem(0);
        resetPosition.Click += (_, _) => MoveItem(selected == 0 ? SoundPosition.Default.Center : DefaultSetup(selected - 1).Center);
        effect.CheckedChanged += (_, _) =>
        {
            if (!refreshing) UpdateRoom(apply: true);
        };

        Shown += (_, _) =>
        {
            Try(RefreshDevices);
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
            meterTimer.Dispose();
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
        top.Controls.Add(Row(settings, save), 2, 0);
        return top;
    }

    private Control BuildInput()
    {
        var card = Card(3, 3);
        card.ColumnStyles.Add(new(SizeType.Absolute, 173));
        card.ColumnStyles.Add(new(SizeType.Percent, 100));
        card.ColumnStyles.Add(new(SizeType.AutoSize));
        card.RowStyles.Add(new(SizeType.Absolute, 22));
        card.RowStyles.Add(new(SizeType.Absolute, 34));
        card.RowStyles.Add(new(SizeType.Percent, 100));
        card.Controls.Add(TextLabel("입력 방식", Muted), 0, 0);
        var inputLabel = TextLabel("소리를 받을 장치 또는 파일", Muted);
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
            button.AccessibleName = delta < 0 ? "시점 왼쪽 회전" : "시점 오른쪽 회전";
            button.Click += (_, _) => plot.OrbitBy(delta);
            return button;
        }
        room.Controls.Add(Toolbar(Title("3D 공간"), effect, ViewStep("◀", -15), orbit, topView, frontView,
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
        room.Controls.Add(TextLabel("우클릭 드래그로 회전  ·  Shift로 높이  ·  ◀ ▶ 시점  ·  휠 확대", Muted), 0, 3);
        panels.Controls.Add(room, 0, 0);
        panels.SetRowSpan(room, 2);

        var devicesCard = Card(1, 4);
        devicesCard.RowStyles.Add(new(SizeType.Absolute, 40));
        devicesCard.RowStyles.Add(new(SizeType.Absolute, 28));
        devicesCard.RowStyles.Add(new(SizeType.Percent, 100));
        devicesCard.RowStyles.Add(new(SizeType.Absolute, 42));
        devicesCard.Controls.Add(Toolbar(Title("출력 장치"), refresh), 0, 0);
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
        outputMode.Width = 125;
        footer.Controls.Add(Row(TextLabel("출력 방식", Muted), outputMode, expand, raw, compensateSource,
            TextLabel("버퍼 ms", Muted), latency), 0, 0);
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
        grid.AccessibleName = "출력 장치와 스피커 좌표";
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
        grid.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "사용", Width = 56, SortMode = DataGridViewColumnSortMode.NotSortable });
        grid.Columns.Add(Column("#", 30, true));
        var device = Column("장치", 126, true);
        device.MinimumWidth = 105;
        device.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        grid.Columns.Add(device);
        grid.Columns.AddRange(Column("X", 58), Column("Y", 58), Column("Z", 58),
            Column("폭", 56), Column("dB", 45), Column("지연", 57), Column("레벨", 57, true));
        for (int axis = 3; axis <= 5; axis++) grid.Columns[axis].Visible = false;
        grid.Columns[6].ToolTipText = "좌우 스피커 간격 (m) · 화면 설정에서 크기와 회전을 조정합니다.";
        grid.Columns[6].DefaultCellStyle.Format = "0.##";
        grid.Columns[7].ToolTipText = "−30 ~ 0 dB";
        grid.Columns[8].ToolTipText = "디스플레이 자체 지연 차이 보정";
        grid.Columns[9].ToolTipText = "출력 신호의 피크 레벨 (dBFS)";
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
                ShowStatus($"스피커 간격은 화면 가로 길이 {panel.Width:0.####} m까지 지정할 수 있습니다.", true);
                args.Cancel = true;
                return;
            }
            var (min, max) = Range(args.ColumnIndex);
            ShowStatus($"{grid.Columns[args.ColumnIndex].HeaderText} 값은 {min} ~ {max} 범위로 입력하세요.", true);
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
        var displays = DisplayDiscovery.Discover();
        physical = devices.Select(device => device.Display
            ? DisplayDiscovery.MatchAudioEndpoint(device.Id, displays) : null).ToArray();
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
        if (selected == index || refreshing || !grid.EndEdit()) return;
        selected = index;
        if (selected == 0 || panels[selected - 1] == null) editingPanel = false;
        if (index == 0) grid.CurrentCell = null;
        else if (grid.CurrentRow?.Index != index - 1) grid.CurrentCell = grid.Rows[index - 1].Cells[2];
        UpdateRoom();
        singleTest.Enabled = audio == null && index != 0;
    }

    private void MoveItem(Vector3 point)
    {
        if (testing || !grid.EndEdit()) return;
        decimal Metres(float value) => Math.Round((decimal)Math.Clamp(value, -20, 20), 2);
        var position = new SoundPosition(Metres(point.X), Metres(point.Y), Metres(point.Z));
        refreshing = true;
        try
        {
            if (selected == 0)
            {
                music = position;
                effect.Checked = true;
            }
            else
            {
                var row = grid.Rows[selected - 1];
                row.Cells[3].Value = position.X;
                row.Cells[4].Value = position.Y;
                row.Cells[5].Value = position.Z;
                if (row.Cells[0].Value is true && !IsOriginal(devices[selected - 1]))
                    effect.Checked = true;
            }
        }
        finally { refreshing = false; }
        UpdateRoom(apply: true);
    }

    private bool IsOriginal(Endpoint device) =>
        SelectedInput == InputMode.DefaultMirror && windowsDefault?.Id == device.Id;

    private void UpdateRoom(bool apply = false)
    {
        if (refreshing) return;
        var rows = ReadRows();
        var layout = rows.Select((row, index) => new RoomSpeaker(index + 1, row.Setup, IsOriginal(row.Device))).ToArray();
        if (apply) audio?.UpdateLayout(rows.Select(row => row.Setup).ToArray(), effect.Checked ? music : null);
        plot.ShowLayout(layout.Where(item => item.Setup.Enabled || item.Original || item.Index == selected).ToArray(),
            music, selected, effect.Checked);
        var speaker = selected == 0 ? null : layout[selected - 1];
        var panel = speaker?.Setup.Panel;
        turnLabel.Text = panel == null ? "모니터 선택" : $"#{selected} 좌우 회전 °";
        turnLabel.ForeColor = panel == null ? Muted : Foreground;
        turnSlider.Enabled = turnDegrees.Enabled = faceListener.Enabled = faceFront.Enabled = panel != null && !testing;
        turnSlider.Display((float)(panel?.Yaw ?? 0), speaker?.Original == true ? LayoutPlot.OriginalColor : Accent);
        updatingAngle = true;
        try { turnDegrees.Value = panel?.Yaw ?? 0; }
        finally { updatingAngle = false; }
        editPanel.Visible = panel != null;
        editPanel.Text = editingPanel ? "위치 조절" : "화면 설정";
        panelEditor.Visible = editingPanel && panel != null;
        coordinates.Visible = !editingPanel || panel == null;
        resetPosition.Visible = coordinates.Visible;
        selectedName.Text = speaker == null ? "음원 위치" : $"스피커 #{selected}";
        selectedName.ForeColor = speaker == null ? LayoutPlot.MusicColor : speaker.Original ? LayoutPlot.OriginalColor : Accent;
        if (panel != null && editingPanel) panelEditor.Display(panel);
        positionHint.Text = panel != null && editingPanel ? PanelSummary(panel)
            : speaker?.Original == true ? "Windows 직접 출력 · 위치만 저장 (m)"
            : speaker?.Setup.Enabled == false ? "사용이 꺼진 장치 · 위치만 저장 (m)"
            : speaker == null ? "음원 거리·좌표 (m)   ·   모니터 선택 → 화면 설정"
            : effect.Checked ? "청취 위치 기준 (m)   ·   오른쪽, 앞, 위가 + 방향"
            : "이동하면 위치 효과가 켜집니다. 단위는 m입니다.";
        selectMusic.Visible = selected != 0;
        coordinates.Display(speaker?.Setup.Center ?? music.Center, selectedName.ForeColor);
        int count = layout.Count(item => item.Setup.Enabled && !item.Original);
        string targets = SelectedInput == InputMode.DefaultMirror ? $"추가 출력 {count}개" : $"출력 {count}개";
        summary.Text = $"{targets}    ·    폭 m  /  지연 ms  /  레벨 dBFS";
        foreach (var item in layout)
        {
            var row = grid.Rows[item.Index - 1];
            row.Cells[1].Style.ForeColor = item.Original ? LayoutPlot.OriginalColor : item.Setup.Enabled ? Accent : Muted;
            if (item.Original) row.Cells[9].Value = "원본";
            else if (Equals(row.Cells[9].Value, "원본")) row.Cells[9].Value = "—";
        }
    }

    private string PanelSummary(DisplayPanel panel)
    {
        var info = physical[selected - 1];
        string size = panel.AutoSize ? info is { Width: > 0, Height: > 0 } ? "EDID" : "추정" : "수동";
        string rotation = panel.AutoRotation && info != null ? "Windows" : "수동";
        string placement = panel.Spread == 0.8m && panel.Bottom == 0.08m ? "스피커 위치 추정" : "스피커 위치 수동";
        return $"크기 {size}  ·  회전 {rotation}  ·  {placement}";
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
        defaultSource.Text = windowsDefault?.Name ?? "Windows 기본 재생 장치를 찾을 수 없습니다.";
        mode.Enabled = capture.Enabled = browse.Enabled = latency.Enabled = raw.Enabled = !playing;
        outputMode.Enabled = !playing && !mirror;
        raw.Visible = mirror;
        compensateSource.Visible = mirror;
        compensateSource.Enabled = !playing;
        expand.Visible = !simultaneous && !mirror;
        expand.Enabled = !playing;
        grid.Columns[0].ReadOnly = playing;
        for (int column = 6; column <= 8; column++) grid.Columns[column].ReadOnly = testing;
        refresh.Enabled = !playing;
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
            hint.Text = "기본 장치는 Windows가 직접 재생합니다. 체크한 추가 장치에 같은 소리와 위치 효과를 보냅니다.";
        }
        else if (wav)
        {
            hint.Text = "PCM·float WAV 파일을 선택하세요. 여러 채널이 들어 있으면 채널 위치대로 출력합니다.";
        }
        else
        {
            var input = capture.SelectedItem as Endpoint;
            bool overlap = input != null && rows.Any(row => row.Device.Id == input.Id && row.Setup.Enabled);
            hint.Text = input == null ? "모니터 출력과 별개의 Windows 재생 장치를 선택하세요."
                : overlap ? "선택한 입력 장치가 출력 목록에도 있습니다. 해당 출력의 체크를 해제하세요."
                : "게임이나 플레이어의 Windows 출력을 위 장치로 지정하면 이 앱이 소리를 받습니다.";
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
        if (live && input == null) throw new InvalidOperationException("소리를 받을 장치를 선택하세요.");
        audio = AudioSession.Start(input, isTest || live || string.IsNullOrWhiteSpace(file.Text) ? null : file.Text,
            speakers, (int)latency.Value, expand.Checked, simultaneous ? OutputMode.Simultaneous : OutputMode.Spatial,
            test, mirrorDefault: mirror, raw: endpointMix && raw.Checked, endpointMix: endpointMix,
            compensateSource: mirror && compensateSource.Checked, position: effect.Checked ? music : null);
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
            bool error = message != "재생이 끝났습니다.";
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
                PlaybackTest.Device => "장치 테스트 중",
                PlaybackTest.Spatial => "공간 테스트 중",
                PlaybackTest.Simultaneous => "동시 테스트 중",
                _ => $"WAV 재생 중  ·  {(simultaneous ? "동시 출력" : "공간 분배")}"
            };
            string rawStatus = endpointMix && raw.Checked ? $" · RAW {audio.RawOutputCount}/{audio.OutputCount}" : "";
            ShowStatus(audio.Warnings.Count > 0 ? string.Join("  ", audio.Warnings)
                : $"{activity}   ·   {audio.Format}   ·   출력 {audio.OutputCount}개{rawStatus}", audio.Warnings.Count > 0);
        }
        UpdateControls();
        meterTimer.Start();
    }

    private void End(string message, bool error = false)
    {
        meterTimer.Stop();
        var session = audio;
        audio = null;
        bool wasTesting = testing;
        testing = false;
        if (wasTesting) UpdateRoom();
        activeMirrorInput = null;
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
            string label = !testing && IsOriginal(endpoint) ? "원본" : peak < 0.00001f ? "—" : $"{20 * MathF.Log10(peak):0}";
            if (!Equals(row.Cells[9].Value, label)) row.Cells[9].Value = label;
        }
    }

    private bool FollowDefaultOutput()
    {
        windowsDefault = Endpoint.GetDefault();
        if (windowsDefault?.Id == activeMirrorInput) return false;
        if (windowsDefault == null)
        {
            End("Windows 기본 재생 장치를 찾을 수 없어 정지했습니다.", true);
        }
        else
        {
            End("Windows 기본 소리 장치가 바뀌었습니다.");
            Play();
        }
        return true;
    }

    private void ShowLiveStatus(AudioSession session)
    {
        bool mirror = activeMirrorInput != null;
        string output = mirror ? "기본 출력 복제" : outputMode.SelectedIndex == 1 ? "동시 출력" : "공간 분배";
        string rawOutput = mirror && raw.Checked && session.OutputCount > 0
            ? $" · RAW {session.RawOutputCount}/{session.OutputCount}" : "";
        float gain = session.SourceGain;
        string compensation = gain > 1 ? $" · 원본 보정 +{20 * MathF.Log10(gain):0.#} dB" : "";
        string waiting = mirror ? "추가 출력 닫힘" : "모니터 출력 닫힘";
        string message = session.OutputCount == 0
            ? $"입력 대기 중 · {waiting} · {session.SelectedOutputCount}개 선택"
            : $"시스템 오디오 재생 중 · {output} · {session.Format} · 출력 {session.OutputCount}개{compensation}{rawOutput}";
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
        profile.Latency = (int)latency.Value;
        profile.Save();
        ShowStatus(audio == null ? "배치를 저장했습니다." : "배치를 저장했습니다. 재생 중입니다.");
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
    public int Latency { get; set; } = 65;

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
            error = $"저장한 배치를 읽을 수 없습니다. {failure.Message}";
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
