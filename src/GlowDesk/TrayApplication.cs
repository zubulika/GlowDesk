using Microsoft.Win32;
using System.Diagnostics;
sealed class TrayApplication : ApplicationContext
{
    readonly NotifyIcon tray = new() { Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath!), Text = "GlowDesk", Visible = true };
    readonly DdcWorker worker;
    readonly BrightnessPopup popup, desktop;
    readonly HotkeyWindow keys;
    readonly ContextMenuStrip menu = new();
    readonly UpdateService updates = new();
    readonly System.Windows.Forms.Timer resume = new() { Interval = 3000 };
    volatile bool closing;
    public TrayApplication()
    {
        Application.ThreadException += OnException;
        var settings = AppSettings.Load();
        worker = new(settings, rows => Post(() =>
        {
            popup!.Render(rows);
            desktop!.Render(rows);
            tray.Text = rows.Length == 0 ? "GlowDesk" : $"GlowDesk: {rows[0].Percent}%" + (rows[0].Unknown ? " (UNKNOWN)" : "");
        }), message => Post(() => Error(message)));
        popup = new(settings, worker.Set, ShowDesktop);
        desktop = new(settings, worker.Set, ShowPopup, true);
        _ = desktop.Handle;
        desktop.Render([]);
        void ShowDesktop()
        {
            popup!.Hide();
            desktop!.Open();
            worker.Refresh();
        }
        _ = popup.Handle;
        popup.Render([]);
        keys = new(worker.Step, Error);
        void ShowPopup()
        {
            popup.Open();
            worker.Refresh();
        }
        tray.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) ShowPopup(); };
        menu.Items.Add("Open GlowDesk", null, (_, _) => ShowDesktop());
        menu.Items.Add("Brightness slider", null, (_, _) => ShowPopup());
        menu.Items.Add("Refresh displays", null, (_, _) => worker.Refresh());
        menu.Items.Add(new ToolStripSeparator());
        var startup = new ToolStripMenuItem("Start with Windows");
        var restartUpdate = new ToolStripMenuItem("Restart to update", null, (_, _) => updates.RestartToUpdate());
        menu.Items.Add(startup);
        menu.Opening += (_, _) => { startup.Checked = StartupRegistration.Enabled; restartUpdate.Enabled = updates.RestartPending; };
        startup.Click += (_, _) => { StartupRegistration.Set(!startup.Checked); startup.Checked = StartupRegistration.Enabled; };
        menu.Items.Add("Open settings file", null, (_, _) => Process.Start("notepad.exe", new[] { AppSettings.FileName }));
        menu.Items.Add("Open log folder", null, (_, _) => Process.Start(new ProcessStartInfo(Log.Folder) { UseShellExecute = true }));
        menu.Items.Add("Check for updates", null, async (_, _) => await CheckForUpdatesAsync(true));
        menu.Items.Add(restartUpdate);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Quit GlowDesk", null, (_, _) => ExitThread());
        tray.ContextMenuStrip = menu;
        resume.Tick += (_, _) => { resume.Stop(); worker.Refresh(); };
        SystemEvents.PowerModeChanged += Power;
        SystemEvents.DisplaySettingsChanged += Display;
        worker.Start();
        if (settings.CheckForUpdates)
            _ = CheckForUpdatesAsync(false);
        if (Environment.GetCommandLineArgs().Contains("--desktop"))
            ShowDesktop();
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
    async Task CheckForUpdatesAsync(bool notify)
    {
        try
        {
            if (notify)
                Notify("Checking for updates…");
            var version = await updates.CheckAndDownloadAsync();
            if (closing)
                return;
            if (version == null)
            {
                if (notify)
                    Notify("GlowDesk is up to date.");
            }
            else
                Notify($"GlowDesk {version} is ready — it will install the next time GlowDesk starts.");
        }
        catch (Exception e)
        {
            Log.Write(e);
            if (notify && !closing)
                Error($"Update check failed: {e.Message}");
        }
    }
    void Notify(string message)
    {
        Log.Write(message);
        try
        {
            tray.ShowBalloonTip(4000, "GlowDesk", message, ToolTipIcon.Info);
        }
        catch (Exception e) { Log.Write(e); }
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
        desktop.Dispose();
        popup.Dispose();
        tray.Visible = false;
        tray.Dispose();
        menu.Dispose();
        Application.ThreadException -= OnException;
        base.ExitThreadCore();
    }
}

