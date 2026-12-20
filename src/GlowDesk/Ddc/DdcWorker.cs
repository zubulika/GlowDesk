using System.Collections.Concurrent;
sealed class DdcWorker(AppSettings settings, Action<MonitorInfo[]> update, Action<string> error) : IDisposable
{
    readonly BlockingCollection<Action> queue = new();
    readonly ConcurrentDictionary<string, int> pending = new();
    readonly StateStore state = new();
    MonitorInfo[] rows = [];
    volatile bool stopped;
    public void Start()
    {
        new Thread(() =>
        {
            foreach (var action in queue.GetConsumingEnumerable())
            {
                if (stopped)
                    break;
                try
                {
                    action();
                }
                catch (Exception e) { Report(e); }
            }
        })
        {
            IsBackground = true,
            Name = "GlowDesk DDC"
        }.Start();
        Refresh();
    }
    void Report(Exception e)
    {
        Log.Write(e);
        error(e.Message);
    }
    void Publish() => update(rows.ToArray());
    void Save(MonitorInfo m)
    {
        try
        {
            state.Save(m);
        }
        catch (Exception e) { Report(e); }
    }
    public void Refresh() => queue.Add(() =>
    {
        rows = MonitorController.Enumerate(error).Where(m => !settings.IgnoreMonitors!.Contains(m.Id)).Select(state.Restore).ToArray();
        ReadAll();
        Publish();
    });
    void ReadAll()
    {
        for (int i = 0; i < rows.Length; i++)
        {
            var m = rows[i];
            try
            {
                var (cur, max) = MonitorController.Read(m);
                rows[i] = m with
                {
                    Percent = AppSettings.Percent(cur, max),
                    Max = max == 0 ? 100 : max,
                    Unknown = false,
                    Offline = false
                };
                Save(rows[i]);
            }
            catch (Exception e) { Report(e); rows[i] = m with { Unknown = true }; }
        }
    }
    public void Step(int direction) => queue.Add(() =>
    {
        ReadAll();
        // Complete this batch before the next key's read, including auto-repeat.
        for (int i = 0; i < rows.Length; i++)
            Apply(i, settings.Step(rows[i].Percent, direction));
        Publish();
    });
    public void Set(string id, int percent)
    {
        if (!pending.TryAdd(id, percent))
        {
            pending[id] = percent;
        }
        queue.Add(() =>
        {
            if (!pending.TryRemove(id, out int latest))
                return;
            int i = Array.FindIndex(rows, m => m.Id == id);
            if (i >= 0)
            {
                Apply(i, settings.Clamp(latest));
                Publish();
            }
        });
    }
    void Apply(int i, int percent)
    {
        var m = rows[i];
        try
        {
            MonitorController.Write(m, AppSettings.Raw(percent, m.Max));
            rows[i] = m with
            {
                Percent = percent,
                Offline = false
            };
            Save(rows[i]);
        }
        catch (Exception e) { Report(e); rows[i] = m with { Offline = m.Unknown }; }
    }
    public void Dispose()
    {
        stopped = true;
        queue.CompleteAdding();
    }
}
