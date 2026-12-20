sealed class HotkeyWindow : NativeWindow, IDisposable
{
    readonly Action<int> step;
    readonly List<int> registered = [];
    public HotkeyWindow(Action<int> step, Action<string> error)
    {
        this.step = step;
        CreateHandle(new CreateParams { Parent = new IntPtr(-3) });
        foreach (int id in new[] { 1, 2 })
        {
            if (NativeMethods.RegisterHotKey(Handle, id, 3, id == 1 ? 0x26u : 0x28u))
                registered.Add(id);
            else
                error("Another app is using Ctrl+Alt+" + (id == 1 ? "Up" : "Down"));
        }
    }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x0312)
            step(m.WParam == 1 ? 1 : -1);
        else
            base.WndProc(ref m);
    }
    public void Dispose()
    {
        foreach (int id in registered)
            NativeMethods.UnregisterHotKey(Handle, id);
        DestroyHandle();
    }
}
