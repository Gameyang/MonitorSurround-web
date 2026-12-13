using System.Drawing.Drawing2D;
using System.Numerics;

namespace MonitorSurround;

internal enum RoomView { Orbit, Top, Front }

internal sealed record RoomSpeaker(int Index, SpeakerSetup Setup, bool Original);

internal sealed record RoomSource(
    string Id, string Name, SoundPosition Position, int? DisplayIndex,
    bool AutoTracked, bool Active, string Color);

internal sealed partial class LayoutPlot : Control
{
    public static readonly Color MusicColor = Color.FromArgb(255, 193, 106);
    public static readonly Color OriginalColor = Color.FromArgb(173, 170, 255);
    private const float InitialYaw = 0.23f, InitialPitch = 0.84f;
    private const float HalfPi = MathF.PI / 2;
    private RoomSpeaker[] speakers = [];
    private RoomSource[] sources = [];
    private int selected;
    private string? selectedSourceId = "default";
    private bool effect;
    private float yaw = InitialYaw, pitch = InitialPitch, zoom = 1;
    private Point anchor;
    private Vector3 startPosition;
    private float startYaw, startPitch;
    private bool rotating, dragging, vertical;
    private string? dragSourceId;
    private decimal? turningFrom;
    private float dragScale;
    private readonly Font labelFont;
    private readonly Font smallFont;

    public event Action<int>? ItemSelected;
    public event Action<string>? SourceSelected;
    public event Action<Vector3>? Moved;
    public event Action<string, Vector3>? SourceMoved;
    public event Action<decimal>? Turned;
    public event Action<RoomView>? ViewChanged;
    public RoomView View { get; private set; }
    private float Unit => DeviceDpi / 144f;
    private PointF Origin => new(Width / 2f, Height * 0.53f);
    private Vector3 RightVector => new(MathF.Cos(yaw), -MathF.Sin(yaw), 0);
    private Vector3 ForwardVector => new(MathF.Sin(yaw), MathF.Cos(yaw), 0);
    private Vector3 UpVector => ForwardVector * MathF.Sin(pitch) + Vector3.UnitZ * MathF.Cos(pitch);
    private Vector3 SelectedPosition => selected == 0
        ? (FindSource(selectedSourceId) ?? sources.FirstOrDefault())?.Position.Center ?? SoundPosition.Default.Center
        : speakers.First(s => s.Index == selected).Setup.Center;

    public LayoutPlot()
    {
        Dock = DockStyle.Fill;
        Margin = new Padding(0, 6, 0, 0);
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = MainForm.Background;
        AccessibleName = L.T("3D 배치 · 음원과 스피커를 끌어서 이동", "3D layout · Drag the sound source and speakers",
            "3D配置 · 音源とスピーカーをドラッグして移動", "3D 布局 · 拖动音源和扬声器以移动");
        AccessibleRole = AccessibleRole.Graphic;
        labelFont = new Font(L.Font, 9f, FontStyle.Bold);
        smallFont = new Font(L.Font, 8f);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            labelFont.Dispose();
            smallFont.Dispose();
        }
        base.Dispose(disposing);
    }

    public void ShowLayout(RoomSpeaker[] layout, RoomSource[] sourceList, int index, string? sourceId, bool enabled)
    {
        speakers = layout;
        sources = sourceList;
        selected = index;
        selectedSourceId = sourceId;
        effect = enabled;
        SendLayout();
        Invalidate();
    }

    private RoomSource? FindSource(string? id) =>
        id == null ? null : sources.FirstOrDefault(item => string.Equals(item.Id, id, StringComparison.OrdinalIgnoreCase));

    private Vector3 VisualPosition(RoomSource source)
    {
        Vector3 position = source.Position.Center;
        if (!source.AutoTracked || source.DisplayIndex is not int displayIndex) return position;
        var speaker = speakers.FirstOrDefault(item => item.Index == displayIndex);
        if (speaker == null) return position;

        var group = sources.Where(item => item.AutoTracked && item.DisplayIndex == displayIndex).ToArray();
        int slot = Array.IndexOf(group, source);
        float offset = group.Length > 1 && slot >= 0 ? (slot - (group.Length - 1) / 2f) * 0.22f : 0f;
        float panelYaw = (float)(speaker.Setup.Panel?.Yaw ?? speaker.Setup.FacingYaw) * MathF.PI / 180f;
        Vector3 front = new(MathF.Sin(panelYaw), -MathF.Cos(panelYaw), 0);
        Vector3 right = new(MathF.Cos(panelYaw), MathF.Sin(panelYaw), 0);
        return position + front * 0.11f + right * offset;
    }

    private static Color ParseColor(string? html)
    {
        if (!string.IsNullOrWhiteSpace(html))
        {
            try { return ColorTranslator.FromHtml(html); }
            catch (Exception) { }
        }
        return MusicColor;
    }

    public void SetView(RoomView view)
    {
        View = view;
        yaw = view == RoomView.Orbit ? InitialYaw : 0;
        pitch = view switch { RoomView.Top => HalfPi, RoomView.Front => 0, _ => InitialPitch };
        zoom = 1;
        SendView();
        ViewChanged?.Invoke(view);
        Invalidate();
    }

    public void OrbitBy(int degrees)
    {
        View = RoomView.Orbit;
        yaw -= degrees * MathF.PI / 180;
        pitch = Math.Max(pitch, 0.22f);
        if (ready) browser!.CoreWebView2.PostWebMessageAsJson(System.Text.Json.JsonSerializer.Serialize(new { orbit = degrees }));
        ViewChanged?.Invoke(View);
        Invalidate();
    }

    // Keep the projection fixed throughout a gesture. Fit changes only after release.
    private float ScaleFactor()
    {
        if (dragging) return dragScale;
        float horizontal = 1.8f, verticalExtent = 1.15f;
        void Include(Vector3 point)
        {
            horizontal = Math.Max(horizontal, Math.Abs(Vector3.Dot(point, RightVector)));
            verticalExtent = Math.Max(verticalExtent, Math.Abs(Vector3.Dot(point, UpVector)));
        }
        foreach (var item in sources)
            Include(VisualPosition(item));
        foreach (var item in speakers)
        {
            Include(item.Setup.Left);
            Include(item.Setup.Right);
        }
        return Math.Max(1, Math.Min((Width * 0.5f - 58 * Unit) / horizontal,
            (Height * 0.47f - 45 * Unit) / verticalExtent) * zoom);
    }

    private PointF Project(Vector3 point, float scale) => new(
        Origin.X + Vector3.Dot(point, RightVector) * scale,
        Origin.Y - Vector3.Dot(point, UpVector) * scale);

    private (bool IsSource, string? SourceId, int SpeakerIndex) HitTest(Point mouse)
    {
        float scale = ScaleFactor();
        bool Near(Vector3 position, float width, float height)
        {
            var point = Project(position, scale);
            return Math.Abs(point.X - mouse.X) <= width * Unit && Math.Abs(point.Y - mouse.Y) <= height * Unit;
        }
        if (selected != 0 && Near(SelectedPosition, 25, 17)) return (false, null, selected);
        foreach (var item in sources.OrderByDescending(s => selected == 0 && string.Equals(s.Id, selectedSourceId, StringComparison.OrdinalIgnoreCase)))
            if (Near(VisualPosition(item), 23, 23)) return (true, item.Id, 0);
        foreach (var item in speakers.OrderByDescending(item => item.Index == selected))
            if (Near(item.Setup.Center, 30, 21)) return (false, null, item.Index);
        return (false, null, -1);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button is not (MouseButtons.Left or MouseButtons.Right)) return;
        Focus();
        anchor = e.Location;
        var hit = HitTest(anchor);
        if (e.Button == MouseButtons.Right)
        {
            turningFrom = hit.IsSource ? null : speakers.FirstOrDefault(item => item.Index == hit.SpeakerIndex)?.Setup.Panel?.Yaw;
            if (turningFrom == null) hit = (false, null, -1);
        }
        if (hit.IsSource && hit.SourceId != null)
        {
            SourceSelected?.Invoke(hit.SourceId);
            if (selected != 0 || !string.Equals(selectedSourceId, hit.SourceId, StringComparison.OrdinalIgnoreCase)) return;
            startPosition = SelectedPosition;
            dragScale = ScaleFactor();
            dragging = true;
            dragSourceId = hit.SourceId;
            vertical = (ModifierKeys & Keys.Shift) != 0;
            Cursor = vertical ? Cursors.SizeNS : Cursors.SizeAll;
        }
        else if (hit.SpeakerIndex >= 0)
        {
            ItemSelected?.Invoke(hit.SpeakerIndex);
            if (selected != hit.SpeakerIndex) return;
            startPosition = SelectedPosition;
            dragScale = ScaleFactor();
            dragging = true;
            dragSourceId = null;
            vertical = (ModifierKeys & Keys.Shift) != 0;
            Cursor = turningFrom != null ? Cursors.SizeWE : vertical ? Cursors.SizeNS : Cursors.SizeAll;
        }
        else
        {
            startYaw = yaw;
            startPitch = pitch;
            rotating = true;
            Cursor = Cursors.SizeAll;
        }
        Capture = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int dx = e.X - anchor.X, dy = e.Y - anchor.Y;
        if (dragging && turningFrom is decimal angle)
        {
            Turned?.Invoke(angle + dx * 96m / DeviceDpi);
        }
        else if (dragging)
        {
            // Invert the projection on the original height plane or the front X/Z plane.
            Vector3 delta;
            if (vertical)
                delta = -Vector3.UnitZ * dy / Math.Max(0.45f, MathF.Cos(pitch));
            else if (View == RoomView.Front)
                delta = Vector3.UnitX * dx - Vector3.UnitZ * dy;
            else
                delta = RightVector * dx - ForwardVector * (dy / MathF.Sin(pitch));
            if (dx != 0 || dy != 0 || SelectedPosition != startPosition)
            {
                if (dragSourceId != null)
                    SourceMoved?.Invoke(dragSourceId, startPosition + delta / dragScale);
                else
                    Moved?.Invoke(startPosition + delta / dragScale);
            }
        }
        else if (rotating && (dx != 0 || dy != 0))
        {
            yaw = startYaw - dx * 0.008f;
            pitch = Math.Clamp(startPitch + dy * 0.008f, 0.22f, HalfPi);
            if (View != RoomView.Orbit)
            {
                View = RoomView.Orbit;
                ViewChanged?.Invoke(View);
            }
            Invalidate();
        }
        else
        {
            var hover = HitTest(e.Location);
            Cursor = !hover.IsSource && hover.SpeakerIndex < 0 ? Cursors.Default : Cursors.Hand;
        }
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (Capture) return;
        dragging = rotating = false;
        dragSourceId = null;
        turningFrom = null;
        Cursor = Cursors.Default;
        Invalidate();
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (dragging || rotating) return;
        zoom = Math.Clamp(zoom * MathF.Pow(1.12f, e.Delta / 120f), 0.35f, 4f);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (Width < 80 || Height < 80) return;
        var graphics = e.Graphics;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        float scale = ScaleFactor();
        using var background = new LinearGradientBrush(ClientRectangle, Color.FromArgb(13, 22, 35),
            Color.FromArgb(19, 34, 47), LinearGradientMode.Vertical);
        graphics.FillRectangle(background, ClientRectangle);
        DrawGrid(graphics, scale);

        foreach (var item in speakers)
        {
            Color color = SpeakerColor(item);
            var target = Project(item.Setup.Center, scale);
            using var ray = new Pen(Color.FromArgb(item.Index == selected ? 135 : 60, color), 1.4f * Unit);
            graphics.DrawLine(ray, Origin, target);
            DrawHeight(graphics, scale, item.Setup.Center, color);
        }
        foreach (var item in sources)
        {
            Color color = ParseColor(item.Color);
            Vector3 visual = VisualPosition(item);
            var sourcePoint = Project(visual, scale);
            int alpha = effect && item.Active ? 190 : 95;
            using var direction = new Pen(Color.FromArgb(alpha, color), 2 * Unit) { DashStyle = DashStyle.Dash };
            graphics.DrawLine(direction, Origin, sourcePoint);
            DrawHeight(graphics, scale, visual, color);
        }
        DrawListener(graphics);
        foreach (var item in speakers.Where(item => item.Index != selected))
            DrawSpeaker(graphics, scale, item);
        foreach (var item in sources.Where(s => selected != 0 || !string.Equals(s.Id, selectedSourceId, StringComparison.OrdinalIgnoreCase)))
            DrawSource(graphics, item, scale);
        if (selected == 0 && FindSource(selectedSourceId) is { } activeSource)
            DrawSource(graphics, activeSource, scale);
        if (selected != 0) DrawSpeaker(graphics, scale, speakers.First(item => item.Index == selected));
        using var border = new Pen(MainForm.Border);
        graphics.DrawRectangle(border, 0, 0, Width - 1, Height - 1);
    }

    private static Color SpeakerColor(RoomSpeaker item) => item.Original ? OriginalColor
        : item.Setup.Enabled ? MainForm.Accent : MainForm.Muted;

    private void DrawGrid(Graphics graphics, float scale)
    {
        // Use an upright grid for front elevation. All other views show the floor.
        bool front = View == RoomView.Front;
        float step = 0.5f;
        while (scale * step < 38 * Unit) step *= 2;
        while (scale * step > 145 * Unit) step /= 2;
        float depth = front ? 1 : MathF.Sin(pitch);
        int lines = (int)MathF.Ceiling((Width + Height / depth) / (scale * step)) + 1;
        float extent = lines * step;
        PointF Plane(float x, float y) => Project(front ? new Vector3(x, 0, y) : new Vector3(x, y, 0), scale);
        using var grid = new Pen(Color.FromArgb(34, 54, 70));
        using var axis = new Pen(Color.FromArgb(60, 87, 108), 1.2f * Unit);
        using var ring = new Pen(Color.FromArgb(67, 111, 137), 1.2f * Unit) { DashStyle = DashStyle.Dash };
        for (int i = -lines; i <= lines; i++)
        {
            float p = step * i;
            graphics.DrawLine(i == 0 ? axis : grid, Plane(p, -extent), Plane(p, extent));
            graphics.DrawLine(i == 0 ? axis : grid, Plane(-extent, p), Plane(extent, p));
        }
        foreach (float radius in new[] { step * 2, step * 4 })
        {
            float r = scale * radius;
            graphics.DrawEllipse(ring, Origin.X - r, Origin.Y - depth * r, r * 2, depth * r * 2);
        }
        float unit = Unit;
        float left = 16 * unit, bottom = Height - 18 * unit;
        using var ruler = new Pen(MainForm.Muted, 1.6f * unit);
        float right = left + scale * step;
        graphics.DrawLine(ruler, left, bottom, right, bottom);
        graphics.DrawLine(ruler, left, bottom - 4 * unit, left, bottom + 4 * unit);
        graphics.DrawLine(ruler, right, bottom - 4 * unit, right, bottom + 4 * unit);
        Caption(graphics, $"{step:0.###} m", (left + right) / 2, bottom - 16 * unit, MainForm.Muted);
        // Project the forward arrow so it continues to point into the room after a rotation.
        var center = new PointF(Width - 43 * unit, 42 * unit);
        using var compass = new Pen(MainForm.Muted, 1.6f * unit) { EndCap = LineCap.ArrowAnchor };
        graphics.DrawLine(compass, center, new PointF(center.X - MathF.Sin(yaw) * 23 * unit,
            center.Y - MathF.Cos(yaw) * 23 * unit));
        Caption(graphics, front ? L.T("위", "Up", "上", "上方") : L.T("앞", "Front", "前", "前方"),
            center.X, center.Y + 14 * unit, MainForm.Muted);
    }

    private void DrawHeight(Graphics graphics, float scale, Vector3 position, Color color)
    {
        if (Math.Abs(position.Z) < 0.005 || View == RoomView.Top) return;
        var ground = Project(position with { Z = 0 }, scale);
        using var pen = new Pen(Color.FromArgb(150, color), 1.5f * Unit) { DashStyle = DashStyle.Dot };
        graphics.DrawLine(pen, ground, Project(position, scale));
        graphics.DrawEllipse(pen, ground.X - 6 * Unit, ground.Y - 3 * Unit, 12 * Unit, 6 * Unit);
    }

    private void DrawListener(Graphics graphics)
    {
        var center = Origin;
        float unit = Unit;
        using var shade = new SolidBrush(Color.FromArgb(170, MainForm.Background));
        using var outline = new Pen(MainForm.Foreground, 2.3f * unit);
        using var ear = new SolidBrush(MainForm.Foreground);
        graphics.FillEllipse(shade, center.X - 22 * unit, center.Y - 22 * unit, 44 * unit, 44 * unit);
        graphics.DrawArc(outline, center.X - 12 * unit, center.Y - 12 * unit, 24 * unit, 25 * unit, 165, 210);
        foreach (int sign in new[] { -1, 1 })
            graphics.FillRoundedRectangle(ear, new RectangleF(center.X + (10 * sign - 3) * unit,
                center.Y - 1 * unit, 6 * unit, 11 * unit), new SizeF(2 * unit, 2 * unit));
        Caption(graphics, L.T("청취 위치", "Listening position", "リスニング位置", "聆听位置"),
            center.X, center.Y + 34 * unit, MainForm.Foreground);
    }

    private void DrawSpeaker(Graphics graphics, float scale, RoomSpeaker item)
    {
        var center = Project(item.Setup.Center, scale);
        float u = Unit;
        Color color = SpeakerColor(item);
        bool active = item.Index == selected;
        using var line = new Pen(color, (active ? 2.6f : 1.6f) * u);
        using var fill = new SolidBrush(Color.FromArgb(18, 37, 50));
        using var tint = new SolidBrush(Color.FromArgb(active ? 72 : 22, color));
        using var pin = new SolidBrush(color);
        var left = Project(item.Setup.Left, scale);
        var right = Project(item.Setup.Right, scale);
        graphics.DrawLine(line, left, right);
        foreach (var point in new[] { left, right })
            graphics.FillEllipse(pin, point.X - 3 * u, point.Y - 3 * u, 6 * u, 6 * u);
        var rect = new RectangleF(center.X - 24 * u, center.Y - 16 * u, 48 * u, 30 * u);
        var radius = new SizeF(5 * u, 5 * u);
        if (active)
        {
            using var highlight = new Pen(Color.FromArgb(85, color), 5 * u);
            graphics.DrawRoundedRectangle(highlight, rect, radius);
        }
        graphics.FillRoundedRectangle(fill, rect, radius);
        graphics.FillRoundedRectangle(tint, rect, radius);
        graphics.DrawRoundedRectangle(line, rect, radius);
        graphics.DrawLine(line, center.X, center.Y + 15 * u, center.X, center.Y + 19 * u);
        graphics.DrawLine(line, center.X - 9 * u, center.Y + 19 * u, center.X + 9 * u, center.Y + 19 * u);
        Caption(graphics, $"#{item.Index}", center.X, center.Y - 1 * u, color, bold: true);
        if (item.Original || !item.Setup.Enabled)
            Caption(graphics, item.Original ? L.T("원본", "Original", "元の出力", "原始输出") : L.T("꺼짐", "Off", "オフ", "关闭"),
                center.X, center.Y - 31 * u, color);
    }

    private void DrawSource(Graphics graphics, RoomSource item, float scale)
    {
        var point = Project(VisualPosition(item), scale);
        float x = point.X, y = point.Y, u = Unit;
        Color color = ParseColor(item.Color);
        bool activeSelection = selected == 0 && string.Equals(item.Id, selectedSourceId, StringComparison.OrdinalIgnoreCase);
        using var fill = new SolidBrush(Color.FromArgb(item.Active ? 255 : 150, color));
        using var glow = new SolidBrush(Color.FromArgb(effect && item.Active ? 50 : 22, color));
        using var halo = new Pen(Color.FromArgb(activeSelection ? 235 : 90, color), 1.8f * u);
        using var note = new Pen(MainForm.Background, 2.8f * u);
        using var dot = new SolidBrush(MainForm.Background);
        graphics.FillEllipse(glow, x - 27 * u, y - 27 * u, 54 * u, 54 * u);
        if (activeSelection) graphics.DrawEllipse(halo, x - 22 * u, y - 22 * u, 44 * u, 44 * u);
        graphics.FillEllipse(fill, x - 17 * u, y - 17 * u, 34 * u, 34 * u);
        graphics.DrawLine(note, x + 2 * u, y + 5 * u, x + 2 * u, y - 8 * u);
        graphics.DrawLine(note, x + 1 * u, y - 8 * u, x + 8 * u, y - 6 * u);
        graphics.FillEllipse(dot, x - 7 * u, y + 1 * u, 10 * u, 8 * u);
        string text = item.AutoTracked && item.DisplayIndex is int displayIdx
            ? $"{item.Name} · #{displayIdx}"
            : item.Name;
        // Prefer the right edge, but avoid drawing over a monitor in elevation view.
        foreach (var offset in new[] { new PointF(45, 0), new PointF(0, -41), new PointF(-45, 0), new PointF(0, 41) })
        {
            var label = new PointF(x + offset.X * u, y + offset.Y * u);
            bool Covers(PointF center) => Math.Abs(label.X - center.X) < 48 * u && Math.Abs(label.Y - center.Y) < 32 * u;
            if (label.X < 23 * u || label.X > Width - 23 * u || label.Y < 14 * u || label.Y > Height - 14 * u ||
                Covers(Origin) || speakers.Any(speaker => Covers(Project(speaker.Setup.Center, scale)))) continue;
            Caption(graphics, text, label.X, label.Y, color, bold: true);
            break;
        }
    }

    private void Caption(Graphics graphics, string text, float x, float y, Color color, bool bold = false)
    {
        var font = bold ? labelFont : smallFont;
        TextRenderer.DrawText(graphics, text, font, new Rectangle((int)x - 65, (int)y - 18, 130, 36),
            color, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }
}
