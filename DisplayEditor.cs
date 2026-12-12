namespace MonitorSurround;

internal sealed class DisplayEditor : TableLayoutPanel
{
    private readonly NumericUpDown width = Number(L.T("화면 가로 cm", "Screen width (cm)", "画面の幅 (cm)", "屏幕宽度（厘米）"), 5, 500);
    private readonly NumericUpDown height = Number(L.T("화면 세로 cm", "Screen height (cm)", "画面の高さ (cm)", "屏幕高度（厘米）"), 5, 500);
    private readonly NumericUpDown inches = Number(L.T("화면 대각선 인치", "Screen diagonal (inches)", "画面の対角線 (インチ)", "屏幕对角线（英寸）"), 2, 280);
    private readonly NumericUpDown yaw = Number(L.T("수평 각도", "Horizontal angle", "水平角度", "水平角度"), -180, 180);
    private readonly NumericUpDown gap = Number(L.T("좌우 스피커 간격 cm", "Speaker spacing (cm)", "左右スピーカー間隔 (cm)", "左右扬声器间距（厘米）"), 0, 500);
    private readonly NumericUpDown bottom = Number(L.T("스피커 하단 기준 cm", "Speaker height from screen bottom (cm)", "画面下端からスピーカーまでの高さ (cm)", "扬声器距屏幕底边的高度（厘米）"), 0, 500);
    private readonly ComboBox rotation = new()
    {
        AccessibleName = L.T("화면 회전", "Screen rotation", "画面の回転", "屏幕旋转"), DropDownStyle = ComboBoxStyle.DropDownList,
        BackColor = MainForm.Background, ForeColor = MainForm.Foreground, FlatStyle = FlatStyle.Flat,
        Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = Padding.Empty
    };
    private DisplayPanel panel = new(0.6m, 0.34m, 0);
    private bool synchronizing;
    public event Action<DisplayPanel>? Changed;
    public event Action? Restore;

    public DisplayEditor()
    {
        Dock = DockStyle.Fill;
        Margin = Padding.Empty;
        ColumnCount = 4;
        RowCount = 4;
        ColumnStyles.Add(new(SizeType.AutoSize));
        ColumnStyles.Add(new(SizeType.Percent, 54));
        ColumnStyles.Add(new(SizeType.AutoSize));
        ColumnStyles.Add(new(SizeType.Percent, 46));
        for (int row = 0; row < 4; row++) RowStyles.Add(new(SizeType.Percent, 25));
        rotation.Items.AddRange([
            L.T("가로 0°", "Landscape 0°", "横 0°", "横向 0°"),
            L.T("세로 90°", "Portrait 90°", "縦 90°", "纵向 90°"),
            L.T("가로 180°", "Landscape 180°", "横 180°", "横向 180°"),
            L.T("세로 270°", "Portrait 270°", "縦 270°", "纵向 270°")
        ]);
        var restore = MainForm.Button(L.T("자동값 복원", "Restore auto values", "自動設定に戻す", "恢复自动值"));
        restore.Margin = Padding.Empty;
        restore.Dock = DockStyle.Fill;
        restore.Click += (_, _) => Restore?.Invoke();
        AddField(L.T("회전", "Rotation", "回転", "旋转"), rotation, 0, 0);
        Controls.Add(restore, 2, 0);
        SetColumnSpan(restore, 2);
        AddField(L.T("대각선 ″", "Diagonal ″", "対角線 ″", "对角线 ″"), inches, 0, 1);
        AddField(L.T("수평 각도 °", "Angle °", "水平角 °", "水平角 °"), yaw, 2, 1);
        AddField(L.T("가로 cm", "Width cm", "幅 cm", "宽 cm"), width, 0, 2);
        AddField(L.T("세로 cm", "Height cm", "高さ cm", "高 cm"), height, 2, 2);
        AddField(L.T("간격 cm", "Spacing cm", "間隔 cm", "间距 cm"), gap, 0, 3);
        AddField(L.T("하단 cm", "Bottom cm", "下端 cm", "底边 cm"), bottom, 2, 3);

        rotation.SelectedIndexChanged += (_, _) =>
        {
            if (!synchronizing) Changed?.Invoke(panel with { Rotation = rotation.SelectedIndex * 90, AutoRotation = false });
        };
        width.ValueChanged += (_, _) => ResizePanel(width.Value / 100, panel.Height);
        height.ValueChanged += (_, _) => ResizePanel(panel.Width, height.Value / 100);
        inches.ValueChanged += (_, _) =>
        {
            if (synchronizing) return;
            decimal ratio = inches.Value / panel.Inches;
            ResizePanel(panel.Width * ratio, panel.Height * ratio);
        };
        yaw.ValueChanged += (_, _) =>
        {
            if (!synchronizing) Changed?.Invoke(panel with { Yaw = yaw.Value });
        };
        gap.ValueChanged += (_, _) =>
        {
            if (!synchronizing) Changed?.Invoke(panel with { Spread = Math.Clamp(gap.Value / (panel.Width * 100), 0, 1) });
        };
        bottom.ValueChanged += (_, _) =>
        {
            if (!synchronizing) Changed?.Invoke(panel with { Bottom = Math.Clamp(bottom.Value / (panel.Height * 100), 0, 1) });
        };
    }

    public void Display(DisplayPanel value)
    {
        panel = value;
        synchronizing = true;
        try
        {
            rotation.SelectedIndex = panel.Rotation / 90;
            width.Value = panel.Width * 100;
            height.Value = panel.Height * 100;
            inches.Value = panel.Inches;
            yaw.Value = panel.Yaw;
            gap.Value = panel.Spacing * 100;
            bottom.Value = panel.Bottom * panel.Height * 100;
        }
        finally { synchronizing = false; }
    }

    private void ResizePanel(decimal w, decimal h)
    {
        if (synchronizing) return;
        Changed?.Invoke(panel with
        {
            Width = Math.Clamp(Math.Round(w, 4), 0.05m, 5),
            Height = Math.Clamp(Math.Round(h, 4), 0.05m, 5),
            AutoSize = false
        });
    }

    private void AddField(string label, Control input, int column, int row)
    {
        Controls.Add(new Label
        {
            Text = label, ForeColor = MainForm.Muted, AutoSize = true,
            Anchor = AnchorStyles.Left, Margin = new(column == 0 ? 0 : 12, 0, 6, 0)
        }, column, row);
        Controls.Add(input, column + 1, row);
    }

    private static NumericUpDown Number(string label, decimal min, decimal max) => new()
    {
        AccessibleName = label, DecimalPlaces = 1, Increment = 0.5m, Minimum = min, Maximum = max,
        Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = Padding.Empty, TextAlign = HorizontalAlignment.Right,
        BorderStyle = BorderStyle.FixedSingle, BackColor = MainForm.Background, ForeColor = MainForm.Foreground
    };
}
