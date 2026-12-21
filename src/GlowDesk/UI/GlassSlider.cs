using System.Drawing.Drawing2D;
using Timer = System.Windows.Forms.Timer;

sealed class GlassSlider : Control
{
    readonly Timer motion = new() { Interval = 15 };
    readonly Timer delay = new();
    readonly AppSettings settings;
    readonly Action<string, int> send;
    MonitorInfo monitor;
    int target;
    float position;
    public GlassSlider(MonitorInfo m, AppSettings settings, Action<string, int> send)
    {
        this.settings = settings;
        this.send = send;
        monitor = m;
        position = target = m.Percent;
        AccessibleName = m.Id + " brightness";
        AccessibleRole = AccessibleRole.Slider;
        DoubleBuffered = true;
        TabStop = true;
        Cursor = Cursors.Hand;
        delay.Interval = settings.DebounceMs;
        delay.Tick += (_, _) => { delay.Stop(); send(monitor.Id, target); };
        motion.Tick += (_, _) =>
        {
            position += (target - position) * (Capture ? .55f : .24f);
            if (Math.Abs(position - target) < .12f)
            {
                position = target;
                motion.Stop();
            }
            Invalidate();
        };
        UpdateReading(m);
    }
    public void UpdateReading(MonitorInfo m)
    {
        monitor = m;
        Enabled = !m.Offline;
        if (!Capture && !delay.Enabled)
            MoveTo(m.Percent, false);
        Invalidate();
    }
    void MoveTo(int value, bool input = true)
    {
        target = input ? settings.Clamp(value) : value;
        if (input)
        {
            delay.Stop();
            delay.Start();
        }
        if (SystemInformation.IsMenuAnimationEnabled)
            motion.Start();
        else
            position = target;
        Invalidate();
    }
    void Seek(int x) => MoveTo((int)Math.Round(100d * (x - LogicalToDeviceUnits(40)) / Math.Max(1, Width - LogicalToDeviceUnits(80))));
    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left || e.Y < LogicalToDeviceUnits(42))
            return;
        Focus();
        Capture = true;
        Seek(e.X);
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (Capture && e.Button == MouseButtons.Left)
            Seek(e.X);
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        Capture = false;
    }
    protected override bool IsInputKey(Keys k) => k is Keys.Left or Keys.Right or Keys.Up or Keys.Down || base.IsInputKey(k);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Left or Keys.Down)
            MoveTo(target - 1);
        if (e.KeyCode is Keys.Right or Keys.Up)
            MoveTo(target + 1);
        if (e.KeyCode == Keys.Home)
            MoveTo(0);
        if (e.KeyCode == Keys.End)
            MoveTo(100);
    }
    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        Invalidate();
    }
    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        Invalidate();
    }
    static GraphicsPath Capsule(float x, float y, float width, float height, float radius)
    {
        var p = new GraphicsPath();
        float d = 2 * radius;
        p.AddArc(x, y, d, d, 180, 90);
        p.AddArc(x + width - d, y, d, d, 270, 90);
        p.AddArc(x + width - d, y + height - d, d, d, 0, 90);
        p.AddArc(x, y + height - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float scale = DeviceDpi / 96f, w = Width / scale;
        g.ScaleTransform(scale, scale);
        using var card = Capsule(1, 1, w - 2, Height / scale - 2, 20);
        using var surface = new LinearGradientBrush(new Point(0, 0), new Point(0, 110), Color.FromArgb(55, 71, 99), Color.FromArgb(29, 40, 62));
        using var edge = new Pen(Color.FromArgb(Focused && ShowFocusCues ? 190 : 50, 202, 230, 255), 1);
        g.FillPath(surface, card);
        g.DrawPath(edge, card);
        using var font = new Font("Segoe UI Semibold", 14, GraphicsUnit.Pixel);
        using var number = new Font("Segoe UI Semibold", 19, GraphicsUnit.Pixel);
        using var format = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
        string title = monitor.Offline ? "Not responding to DDC/CI" : monitor.Id;
        g.DrawString(title, font, Brushes.White, new RectangleF(18, 14, w - 103, 23), format);
        var label = monitor.Unknown ? "UNKNOWN" : target + "%";
        format.Alignment = StringAlignment.Far;
        g.DrawString(label, monitor.Unknown ? font : number, Brushes.White, new RectangleF(w - 112, 11, 94, 30), format);
        using var rail = Capsule(18, 46, w - 36, 44, 22);
        using var dark = new SolidBrush(Color.FromArgb(17, 26, 45));
        g.FillPath(dark, rail);
        float x = 40 + (w - 80) * position / 100;
        using var fill = Capsule(18, 46, x + 4, 44, 22);
        using var sky = new LinearGradientBrush(new Point(0, 46), new Point((int)w, 46), Color.FromArgb(98, 155, 255), Color.FromArgb(134, 239, 237));
        g.FillPath(sky, fill);
        using var shine = new LinearGradientBrush(new Point(0, 46), new Point(0, 91), Color.FromArgb(80, 255, 255, 255), Color.Transparent);
        shine.WrapMode = WrapMode.TileFlipY;
        g.FillPath(shine, fill);
        g.DrawPath(edge, rail);
        using var shadow = new SolidBrush(Color.FromArgb(45, 0, 20, 65));
        g.FillEllipse(shadow, x - 19, 51, 38, 38);
        g.FillEllipse(Brushes.White, x - 18, 50, 36, 36);
        using var ink = new Pen(Color.FromArgb(32, 57, 98), 1.8f);
        g.TranslateTransform(x, 68);
        g.DrawEllipse(ink, -5, -5, 10, 10);
        for (int i = 0; i < 8; i++)
        {
            g.DrawLine(ink, 0, -8, 0, -11);
            g.RotateTransform(45);
        }
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            motion.Dispose();
            delay.Dispose();
        }
        base.Dispose(disposing);
    }
}
