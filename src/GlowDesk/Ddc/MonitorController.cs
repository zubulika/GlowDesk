using static NativeMethods;
using System.ComponentModel;
using System.Runtime.InteropServices;
static class MonitorController
{
    static void Check(bool ok, string operation)
    {
        int error = Marshal.GetLastWin32Error();
        Log.Write(operation + (ok ? " OK" : $" FAILED Win32 {error}"));
        if (!ok)
            throw new Win32Exception(error, $"{operation} FAILED Win32 {error}");
    }
    static void Open(nint display, Action<PHYSICAL_MONITOR[]> use)
    {
        Check(GetNumberOfPhysicalMonitorsFromHMONITOR(display, out var count), "Count");
        if (count == 0)
            return;
        var array = new PHYSICAL_MONITOR[count];
        Check(GetPhysicalMonitorsFromHMONITOR(display, count, array), "Open");
        try
        {
            use(array);
        }
        finally
        {
            Check(DestroyPhysicalMonitors(count, array), "Destroy");
        }
    }
    public static List<MonitorInfo> Enumerate(Action<string> error)
    {
        List<nint> displays = [];
        List<MonitorInfo> result = [];
        bool Collect(nint h, nint dc, ref RECT r, nint data)
        {
            displays.Add(h);
            return true;
        }
        Check(EnumDisplayMonitors(0, 0, Collect, 0), "EnumDisplayMonitors");
        Dictionary<string, int> indices = new();
        foreach (var display in displays)
            try
            {
                Open(display, array =>
                {
                    for (int i = 0; i < array.Length; i++)
                    {
                        var name = array[i].szPhysicalMonitorDescription;
                        var id = $"{name} #{indices[name] = indices.GetValueOrDefault(name) + 1}";
                        if (name.Contains("Built-in", StringComparison.OrdinalIgnoreCase) || name.Contains("Internal", StringComparison.OrdinalIgnoreCase))
                        {
                            Log.Write("Skipped " + id);
                            continue;
                        }
                        Log.Write("Found " + id);
                        result.Add(new(id, name, display, i));
                    }
                });
            }
            catch (Exception e) { Log.Write(e); error(e.Message); }
        Log.Write($"Enumerated {result.Count}");
        return result;
    }
    static void WithHandle(MonitorInfo m, Action<nint> use)
    {
        bool found = false;
        Open(m.Display, a =>
        {
            if (m.Index < a.Length && a[m.Index].szPhysicalMonitorDescription == m.Description)
            {
                found = true;
                use(a[m.Index].hPhysicalMonitor);
            }
        });
        if (!found)
            throw new IOException("Display changed: " + m.Id);
    }
    public static (uint, uint) Read(MonitorInfo m)
    {
        uint cur = 0, max = 0;
        WithHandle(m, h => Check(GetVCPFeatureAndVCPFeatureReply(h, 0x10, 0, out cur, out max), $"{m.Id} read {cur}/{max}"));
        return (cur, max);
    }
    public static void Write(MonitorInfo m, uint raw) => WithHandle(m, h => Check(SetVCPFeature(h, 0x10, raw), $"{m.Id} write {raw}"));
    public static void Probe()
    {
        foreach (var m in Enumerate(Console.WriteLine))
        {
            Console.WriteLine($"{m.Id} | {m.Description}");
            uint cur;
            try
            {
                (cur, uint max) = Read(m);
                Console.WriteLine($"current={cur} max={max}");
            }
            catch (Exception e) { Console.WriteLine(e.Message + " | write SKIPPED (unknown current)"); continue; }
            try
            {
                Write(m, cur);
                Console.WriteLine("write OK");
            }
            catch (Exception e) { Console.WriteLine(e.Message); }
        }
    }
}
