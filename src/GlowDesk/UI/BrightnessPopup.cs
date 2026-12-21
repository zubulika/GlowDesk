using System.Diagnostics;
sealed class BrightnessPopup : Form
{
    readonly Dictionary<string, GlassSlider> sliders = new();
    readonly FlowLayoutPanel stack = new() { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true };
    readonly AppSettings settings;
    readonly Action<string, int> set;
    readonly bool desktop;
    readonly Label empty = new() { Text = "No external displays found", AutoSize = true };
    public BrightnessPopup(AppSettings settings, Action<string, int> set, Action openOther, bool desktop = false)
    {
        this.settings = settings;
        this.set = set;
        this.desktop = desktop;
        Text = "GlowDesk";
        Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath!);
        BackColor = Color.FromArgb(17, 25, 41);
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 10);
        FormBorderStyle = desktop ? FormBorderStyle.FixedSingle : FormBorderStyle.None;
        MaximizeBox = false;
        TopMost = !desktop;
        ShowInTaskbar = desktop;
        StartPosition = desktop ? FormStartPosition.CenterScreen : FormStartPosition.Manual;
        KeyPreview = true;
        if (!desktop)
            Deactivate += (_, _) => Hide();
        FormClosing += (_, e) => { if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); } };
        KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) Hide(); };
        int width = desktop ? 660 : 406;
        ClientSize = new Size(width, desktop ? 486 : 178);
        void Caption(string text, int x, int y, int size, bool bold = false)
        {
            Controls.Add(new Label { Text = text, AutoSize = true, Location = new Point(x, y), Font = new Font(bold ? "Segoe UI Semibold" : "Segoe UI", size), ForeColor = bold ? Color.White : Color.LightSteelBlue });
        }
        void ButtonAt(string text, int x, int y, int w, Action action)
        {
            var b = new Button { Text = text, Bounds = new Rectangle(x, y, w, 34), BackColor = Color.FromArgb(37, 52, 78), ForeColor = Color.FromArgb(178, 222, 255), FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand };
            b.FlatAppearance.BorderSize = 0;
            b.Click += (_, _) => action();
            Controls.Add(b);
        }
        Caption(desktop ? "Displays" : "Brightness", desktop ? 26 : 17, desktop ? 22 : 15, desktop ? 21 : 13, true);
        ButtonAt(desktop ? "Quick slider" : "Open desktop", width - (desktop ? 156 : 136), desktop ? 28 : 12, 118, openOther);
        if (desktop)
        {
            Caption("Adjust each monitor here or use the shortcuts to change all displays.", 28, 71, 10);
            Caption("Preferences", 28, 324, 15, true);
            Caption($"Ctrl + Alt + ↑ / ↓      {settings.StepPercent}% steps       ·       Range {settings.MinPercent}–{settings.MaxPercent}%", 28, 368, 10);
            ButtonAt("Edit settings", 488, 361, 134, () => Process.Start("notepad.exe", new[] { AppSettings.FileName }));
            var startup = new CheckBox { Text = "Start with Windows", AutoSize = true, Location = new Point(30, 418) };
            Activated += (_, _) => startup.Checked = StartupRegistration.Enabled;
            startup.Click += (_, _) => StartupRegistration.Set(startup.Checked);
            Controls.Add(startup);
            Caption("Restart GlowDesk after editing the settings file.", 270, 419, 9);
        }
        stack.Bounds = desktop ? new Rectangle(28, 115, 604, 190) : new Rectangle(16, 54, 374, 112);
        Controls.Add(stack);
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        DpiChanged += (_, _) => Arrange();
    }
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int mode = 2;
        NativeMethods.DwmSetWindowAttribute(Handle, 33, ref mode, 4);
        mode = 1;
        NativeMethods.DwmSetWindowAttribute(Handle, 20, ref mode, 4);
    }
    public void Open()
    {
        Arrange();
        Show();
        WindowState = FormWindowState.Normal;
        Activate();
    }
    void Arrange()
    {
        if (desktop)
            return;
        var area = Screen.PrimaryScreen!.WorkingArea;
        int gap = LogicalToDeviceUnits(12);
        stack.Height = Math.Min(LogicalToDeviceUnits(Math.Max(1, sliders.Count) * 114), area.Height - LogicalToDeviceUnits(100));
        Height = stack.Bottom + gap;
        Location = new Point(area.Right - Width - gap, area.Bottom - Height - gap);
    }
    public void Render(MonitorInfo[] rows)
    {
        if (!sliders.Keys.SequenceEqual(rows.Select(m => m.Id)) || stack.Controls.Count == 0)
        {
            stack.SuspendLayout();
            stack.Controls.Clear();
            foreach (var slider in sliders.Values)
                slider.Dispose();
            sliders.Clear();
            ArrangeForRows(rows);
            stack.ResumeLayout();
            Arrange();
        }
        foreach (var m in rows)
            sliders[m.Id].UpdateReading(m);
    }
    void ArrangeForRows(MonitorInfo[] rows)
    {
        if (rows.Length == 0)
            stack.Controls.Add(empty);
        foreach (var m in rows)
        {
            var slider = new GlassSlider(m, settings, set) { Margin = new Padding(0, 0, 0, LogicalToDeviceUnits(8)), Size = LogicalToDeviceUnits(new Size(desktop ? 580 : 372, 106)) };
            sliders.Add(m.Id, slider);
            stack.Controls.Add(slider);
        }
    }
}
