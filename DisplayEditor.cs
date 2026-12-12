namespace MonitorSurround;

internal sealed class DisplayEditor : TableLayoutPanel
{
    private readonly NumericUpDown width = Number("화면 가로 cm", 5, 500);
    private readonly NumericUpDown height = Number("화면 세로 cm", 5, 500);
    private readonly NumericUpDown inches = Number("화면 대각선 인치", 2, 280);
    private readonly NumericUpDown yaw = Number("수평 각도", -180, 180);
    private readonly NumericUpDown gap = Number("좌우 스피커 간격 cm", 0, 500);
    private readonly NumericUpDown bottom = Number("스피커 하단 기준 cm", 0, 500);
    private readonly ComboBox rotation = new()
    {
        AccessibleName = "화면 회전", DropDownStyle = ComboBoxStyle.DropDownList,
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
        rotation.Items.AddRange(["가로 0°", "세로 90°", "가로 180°", "세로 270°"]);
        var restore = MainForm.Button("자동값 복원");
        restore.Margin = Padding.Empty;
        restore.Dock = DockStyle.Fill;
        restore.Click += (_, _) => Restore?.Invoke();
        AddField("회전", rotation, 0, 0);
        Controls.Add(restore, 2, 0);
        SetColumnSpan(restore, 2);
        AddField("대각선 ″", inches, 0, 1);
        AddField("수평 각도 °", yaw, 2, 1);
        AddField("가로 cm", width, 0, 2);
        AddField("세로 cm", height, 2, 2);
        AddField("간격 cm", gap, 0, 3);
        AddField("하단 cm", bottom, 2, 3);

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
