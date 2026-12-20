using Timer = System.Windows.Forms.Timer;
sealed class BrightnessPopup : Form
{
    readonly Dictionary<string, (Label Name, TrackBar Bar, Label Value, Timer Delay)> controls = new();
    readonly AppSettings settings;
    readonly Action<string, int> set;
    public BrightnessPopup(AppSettings settings, Action<string, int> set)
    {
        this.settings = settings;
        this.set = set;
        FormBorderStyle = FormBorderStyle.None;
        TopMost = true;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        KeyPreview = true;
        Deactivate += (_, _) => Hide();
        KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) Hide(); };
        DpiChanged += (_, _) => Arrange();
    }
    public void Open()
    {
        Arrange();
        Show();
        Activate();
    }
    void Arrange()
    {
        var area = Screen.PrimaryScreen!.WorkingArea;
        int gap = LogicalToDeviceUnits(12);
        Size = LogicalToDeviceUnits(new Size(400, Math.Max(1, controls.Count) * 85 + 16));
        Location = new Point(area.Right - Width - gap, area.Bottom - Height - gap);
    }
    void ClearRows()
    {
        foreach (var row in controls.Values)
            row.Delay.Dispose();
        controls.Clear();
        while (Controls.Count > 0)
            Controls[0].Dispose();
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing)
            ClearRows();
        base.Dispose(disposing);
    }
    public void Render(MonitorInfo[] rows)
    {
        if (!controls.Keys.SequenceEqual(rows.Select(m => m.Id)) || Controls.Count == 0)
        {
            ClearRows();
            if (rows.Length == 0)
                Controls.Add(new Label { Text = "No external monitors found", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter });
            foreach (var m in rows)
            {
                int top = 12 + controls.Count * 85;
                var name = new Label { AutoEllipsis = true };
                var bar = new TrackBar { Minimum = 0, Maximum = 100, TickStyle = TickStyle.None, AutoSize = false };
                var value = new Label { TextAlign = ContentAlignment.MiddleRight };
                void Place(Control c, int x, int y, int width, int height)
                {
                    c.Location = new Point(LogicalToDeviceUnits(x), LogicalToDeviceUnits(y));
                    c.Size = LogicalToDeviceUnits(new Size(width, height));
                    Controls.Add(c);
                }
                Place(name, 16, top, 370, 24);
                Place(bar, 8, top + 30, 247, 38);
                Place(value, 255, top + 27, 130, 30);
                var delay = new Timer { Interval = settings.DebounceMs };
                delay.Tick += (_, _) => { delay.Stop(); set(m.Id, bar.Value); };
                bar.Scroll += (_, _) =>
                {
                    bar.Value = settings.Clamp(bar.Value);
                    value.Text = $"{bar.Value}%";
                    delay.Stop();
                    delay.Start();
                };
                controls.Add(m.Id, (name, bar, value, delay));
            }
            Arrange();
        }
        foreach (var m in rows)
        {
            var row = controls[m.Id];
            row.Name.Text = m.Offline ? "Not responding to DDC/CI — " + m.Id : m.Id;
            row.Bar.Enabled = !m.Offline;
            if (row.Delay.Enabled || row.Bar.Capture)
                continue;
            row.Bar.Value = m.Percent;
            row.Value.Text = (m.Unknown ? "UNKNOWN  " : "") + m.Percent + "%";
        }
    }
}
