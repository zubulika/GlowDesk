using System.Text.Json;
class StateStore
{
    record Value(int Percent, uint Max);
    readonly string file = Path.Combine(Log.Root, "state.json");
    readonly Dictionary<string, Value> values = new();
    public StateStore()
    {
        try
        {
            if (File.Exists(file))
                values = JsonSerializer.Deserialize<Dictionary<string, Value>>(File.ReadAllText(file)) ?? new();
        }
        catch (Exception e) { Log.Write(e); }
    }
    public MonitorInfo Restore(MonitorInfo m) => values.GetValueOrDefault(m.Id) is Value v ? m with { Percent = Math.Clamp(v.Percent, 0, 100), Max = v.Max } : m;
    public void Save(MonitorInfo m)
    {
        values[m.Id] = new(m.Percent, m.Max);
        File.WriteAllText(file + ".tmp", JsonSerializer.Serialize(values));
        File.Move(file + ".tmp", file, true);
    }
}
