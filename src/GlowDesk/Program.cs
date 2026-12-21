using Velopack;
static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        VelopackApp.Build().Run();
        using var mutex = new Mutex(true, "GlowDesk.SingleInstance", out var first);
        if (!first)
            return;
        if (args.Contains("--probe"))
        {
            if (!Console.IsOutputRedirected)
                NativeMethods.AttachConsole(uint.MaxValue);
            var thread = new Thread(() => { try { MonitorController.Probe(); } catch (Exception e) { Log.Write(e); Console.WriteLine(e.Message); } }) { IsBackground = true };
            thread.Start();
            thread.Join();
            return;
        }

        ApplicationConfiguration.Initialize();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        using var app = new TrayApplication();
        Application.Run(app);
    }
}
