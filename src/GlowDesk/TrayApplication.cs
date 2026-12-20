using Microsoft.Win32;
using System.Diagnostics;
sealed class TrayApplication : ApplicationContext
{
    readonly NotifyIcon tray = new() { Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath!), Text = "GlowDesk", Visible = true };
    readonly DdcWorker worker;
    readonly BrightnessPopup popup;
    readonly HotkeyWindow keys;
    readonly ContextMenuStrip menu = new();
    readonly System.Windows.Forms.Timer resume = new() { Interval = 3000 };
    volatile bool closing;
    public TrayApplication()
    {
        Application.ThreadException += OnException;
        var settings = AppSettings.Load();
        worker = new(settings, rows => Post(() =>
        {
            popup!.Render(rows);
            tray.Text = rows.Length == 0 ? "GlowDesk" : $"GlowDesk: {rows[0].Percent}%" + (rows[0].Unknown ? " (UNKNOWN)" : "");
        }), message => Post(() => Error(message)));
        popup = new(settings, worker.Set);
        _ = popup.Handle;
        popup.Render([]);
        keys = new(worker.Step, Error);
        void ShowPopup()
        {
            popup.Open();
            worker.Refresh();
        }
        tray.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) ShowPopup(); };
        menu.Items.Add("Show", null, (_, _) => ShowPopup());
        var startup = new ToolStripMenuItem("Start with Windows");
        menu.Items.Add(startup);
        menu.Opening += (_, _) => startup.Checked = StartupRegistration.Enabled;
        startup.Click += (_, _) => { StartupRegistration.Set(!startup.Checked); startup.Checked = StartupRegistration.Enabled; };
        menu.Items.Add("Open settings file", null, (_, _) => Process.Start("notepad.exe", new[] { AppSettings.FileName }));
        menu.Items.Add("Open log folder", null, (_, _) => Process.Start(new ProcessStartInfo(Log.Folder) { UseShellExecute = true }));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => ExitThread());
        tray.ContextMenuStrip = menu;
        resume.Tick += (_, _) => { resume.Stop(); worker.Refresh(); };
        SystemEvents.PowerModeChanged += Power;
        SystemEvents.DisplaySettingsChanged += Display;
        worker.Start();
    }
    void Post(Action action)
    {
        if (closing)
            return;
        try
        {
            popup.BeginInvoke(() => { if (!closing) action(); });
        }
        catch (InvalidOperationException) when (closing) { }
    }
    void Display(object? sender, EventArgs e) => Post(worker.Refresh);
    void Power(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume)
            Post(() => { resume.Stop(); resume.Start(); });
    }
    void OnException(object sender, ThreadExceptionEventArgs e)
    {
        Log.Write(e.Exception);
        Error(e.Exception.Message);
    }
    void Error(string message)
    {
        Log.Write(message);
        try
        {
            tray.ShowBalloonTip(4000, "GlowDesk", message, ToolTipIcon.Warning);
        }
        catch (Exception e) { Log.Write(e); }
    }
    protected override void ExitThreadCore()
    {
        closing = true;
        SystemEvents.PowerModeChanged -= Power;
        SystemEvents.DisplaySettingsChanged -= Display;
        resume.Dispose();
        keys.Dispose();
        worker.Dispose();
        popup.Dispose();
        tray.Visible = false;
        tray.Dispose();
        menu.Dispose();
        Application.ThreadException -= OnException;
        base.ExitThreadCore();
    }
}
