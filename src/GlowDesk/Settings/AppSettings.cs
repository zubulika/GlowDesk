using System.Text.Json;
public record AppSettings(int StepPercent = 10, int MinPercent = 10, int MaxPercent = 100, int DebounceMs = 150, string[]? IgnoreMonitors = null, bool CheckForUpdates = true)
{
    public static readonly string FileName = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GlowDesk", "settings.json");
    public static AppSettings Parse(string json, Action<string> warn)
    {
        try
        {
            var s = JsonSerializer.Deserialize<AppSettings>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? throw new JsonException();
            var limits = s.MinPercent >= 0 && s.MaxPercent <= 100 && s.MinPercent < s.MaxPercent;
            var valid = s with
            {
                StepPercent = s.StepPercent is > 0 and <= 100 ? s.StepPercent : 10,
                MinPercent = limits ? s.MinPercent : 10,
                MaxPercent = limits ? s.MaxPercent : 100,
                DebounceMs = s.DebounceMs is > 0 and <= 10000 ? s.DebounceMs : 150
            };
            if (valid != s)
                warn("Invalid settings replaced with defaults");
            return valid with
            {
                IgnoreMonitors = s.IgnoreMonitors ?? []
            };
        }
        catch (JsonException e) { warn(e.Message); return new(IgnoreMonitors: []); }
    }
    public static AppSettings Load()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FileName)!);
            if (!File.Exists(FileName))
                File.WriteAllText(FileName, JsonSerializer.Serialize(new AppSettings(IgnoreMonitors: []), new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true }));
            return Parse(File.ReadAllText(FileName), Log.Write);
        }
        catch (Exception e) { Log.Write(e); return new(IgnoreMonitors: []); }
    }
    public int Clamp(int value) => Math.Clamp(value, MinPercent, MaxPercent);
    public int Step(int value, int direction) => Clamp(value + direction * StepPercent);
    public static int Percent(uint raw, uint max) => (int)Math.Min(100, Math.Round(raw * 100d / (max == 0 ? 100 : max)));
    public static uint Raw(int percent, uint max) => (uint)Math.Round(Math.Clamp(percent, 0, 100) * (double)(max == 0 ? 100 : max) / 100);
}

