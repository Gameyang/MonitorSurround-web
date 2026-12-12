using System.Drawing.Drawing2D;
using System.Numerics;

namespace MonitorSurround;

internal sealed class PositionEditor : TableLayoutPanel
{
    private readonly NumericUpDown[] fields = new NumericUpDown[4];
    private readonly AdjustmentSlider[] sliders = new AdjustmentSlider[4];
    private Vector3 position;
    private Vector3 direction = Vector3.UnitY;
    private bool synchronizing;
    public event Action<Vector3>? Moved;

    public PositionEditor()
    {
        Dock = DockStyle.Fill;
        Margin = Padding.Empty;
        ColumnCount = 3;
        RowCount = 4;
        ColumnStyles.Add(new(SizeType.AutoSize));
        ColumnStyles.Add(new(SizeType.Percent, 100));
        ColumnStyles.Add(new(SizeType.Absolute, 100));
        string[] names =
        [
            L.T("거리", "Distance", "距離", "距离"),
            L.T("좌우 X", "Left/right X", "左右 X", "左右 X"),
            L.T("앞뒤 Y", "Front/back Y", "前後 Y", "前后 Y"),
            L.T("높이 Z", "Height Z", "高さ Z", "高度 Z")
        ];
        for (int i = 0; i < names.Length; i++)
        {
            int index = i;
            RowStyles.Add(new(SizeType.Percent, 25));
            var caption = new Label
            {
                Text = names[i], ForeColor = MainForm.Muted, AutoSize = true,
                Anchor = AnchorStyles.Left, Margin = new(0, 0, 8, 0)
            };
            var field = new NumericUpDown
            {
                DecimalPlaces = 2, Increment = 0.05m, Minimum = i == 0 ? 0 : -20,
                Maximum = i == 0 ? 34.65m : 20, TextAlign = HorizontalAlignment.Right,
                BackColor = MainForm.Background, ForeColor = MainForm.Foreground,
                BorderStyle = BorderStyle.FixedSingle, Anchor = AnchorStyles.Left | AnchorStyles.Right,
                AccessibleName = $"{names[i]} (m)", Margin = new(8, 0, 0, 0)
            };
            var slider = new AdjustmentSlider(i == 0 ? 34.65f : 20f, radial: i == 0)
            {
                AccessibleName = L.F("{0} 조절", "Adjust {0}", "{0}を調整", "调整{0}", names[i]),
                Dock = DockStyle.Fill, Margin = Padding.Empty
            };
            slider.Changed += value => Change(index, value);
            field.ValueChanged += (_, _) =>
            {
                if (!synchronizing) Change(index, (float)field.Value);
            };
            fields[i] = field;
            sliders[i] = slider;
            Controls.Add(caption, 0, i);
            Controls.Add(slider, 1, i);
            Controls.Add(field, 2, i);
        }
    }

    public void Display(Vector3 point, Color color)
    {
        position = point;
        float distance = point.Length();
        if (distance > 0 && !sliders[0].Capture) direction = point / distance;
        synchronizing = true;
        try
        {
            for (int i = 0; i < fields.Length; i++)
            {
                float value = i == 0 ? distance : point[i - 1];
                fields[i].Value = Math.Clamp(Math.Round((decimal)value, 2), fields[i].Minimum, fields[i].Maximum);
                sliders[i].Display(value, color);
            }
        }
        finally
        {
            synchronizing = false;
        }
    }

    private void Change(int index, float value)
    {
        var point = position;
        if (index == 0)
        {
            var absolute = Vector3.Abs(direction);
            float limit = 20 / Math.Max(absolute.X, Math.Max(absolute.Y, absolute.Z));
            point = direction * Math.Min(value, limit);
        }
        else point[index - 1] = value;
        Moved?.Invoke(point);
    }

    internal sealed class AdjustmentSlider : Control
    {
        private readonly float limit;
        private readonly bool radial, linear;
        private bool dragging;
        private float value;
        private Color color;
        private float PaddingX => Math.Max(7, DeviceDpi / 16f);
        public event Action<float>? Changed;

        public AdjustmentSlider(float limit, bool radial = false, bool linear = false)
        {
            this.limit = limit;
            this.radial = radial;
            this.linear = linear;
            DoubleBuffered = true;
            ResizeRedraw = true;
            TabStop = false;
            AccessibleRole = AccessibleRole.Slider;
            Cursor = Cursors.Hand;
        }

        public void Display(float number, Color accent)
        {
            value = number;
            color = accent;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            float y = Height / 2f, inset = PaddingX;
            float start = radial ? inset : Width / 2f;
            float fraction = linear ? value / limit : MathF.CopySign(MathF.Sqrt(Math.Abs(value) / limit), value);
            float x = start + fraction * (Width - inset - start);
            var graphics = e.Graphics;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var track = new Pen(MainForm.Border, 4);
            using var active = new Pen(Enabled ? color : MainForm.Border, 4);
            using var knob = new SolidBrush(Enabled ? color : MainForm.Muted);
            graphics.DrawLine(track, inset, y, Width - inset, y);
            if (linear)
            {
                using var tick = new Pen(MainForm.Muted);
                for (int i = -2; i <= 2; i++)
                {
                    float p = start + i * (Width - inset - start) / 2;
                    graphics.DrawLine(tick, p, y - 5, p, y + 5);
                }
            }
            graphics.DrawLine(active, start, y, x, y);
            float radius = inset * 0.72f;
            graphics.FillEllipse(knob, x - radius, y - radius, radius * 2, radius * 2);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            dragging = true;
            Capture = true;
            SetFromPointer(e.X);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (dragging) SetFromPointer(e.X);
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (!Capture) dragging = false;
        }

        private void SetFromPointer(int x)
        {
            // Give the first few metres around the listener more travel than the room edges.
            float fraction = Math.Clamp((x - PaddingX) / Math.Max(1, Width - 2 * PaddingX), 0, 1);
            float unit = radial ? fraction : 2 * fraction - 1;
            Changed?.Invoke((linear ? unit : unit * Math.Abs(unit)) * limit);
        }
    }
}
