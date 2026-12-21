using Xunit;
public class LogicTests
{
    [Theory]
    [InlineData(15, -1, 10)]
    [InlineData(95, 1, 100)]
    [InlineData(50, -1, 40)]
    [InlineData(50, 1, 60)]
    public void Step(int value, int direction, int expected) => Assert.Equal(expected, new AppSettings().Step(value, direction));
    [Fact]
    public void Limits()
    {
        var s = new AppSettings(5, 20, 80);
        Assert.Equal(20, s.Clamp(-1));
        Assert.Equal(80, s.Step(79, 1));
    }
    [Theory]
    [InlineData(1, 3, 33)]
    [InlineData(2, 3, 67)]
    [InlineData(40, 0, 40)]
    [InlineData(255, 200, 100)]
    public void Percent(int raw, int max, int expected) => Assert.Equal(expected, AppSettings.Percent((uint)raw, (uint)max));
    [Theory]
    [InlineData(33, 255, 84)]
    [InlineData(80, 0, 80)]
    [InlineData(-5, 100, 0)]
    [InlineData(120, 255, 255)]
    public void Raw(int percent, int max, int expected) => Assert.Equal((uint)expected, AppSettings.Raw(percent, (uint)max));
    [Theory]
    [InlineData("{}")]
    [InlineData("invalid")]
    [InlineData("""{"stepPercent":0,"minPercent":90,"maxPercent":30,"debounceMs":-1}""")]
    public void Defaults(string json)
    {
        var warnings = new List<string>();
        var s = AppSettings.Parse(json, warnings.Add);
        Assert.Equal((10, 10, 100, 150), (s.StepPercent, s.MinPercent, s.MaxPercent, s.DebounceMs));
        Assert.Empty(s.IgnoreMonitors);
        Assert.Equal(json != "{}", warnings.Count > 0);
    }
    [Fact]
    public void Custom()
    {
        var s = AppSettings.Parse("""{"stepPercent":3,"ignoreMonitors":["A #1"]}""", Assert.Fail);
        Assert.Equal(3, s.StepPercent);
        Assert.Equal("A #1", Assert.Single(s.IgnoreMonitors));
        Assert.Equal(150, s.DebounceMs);
    }
    [Fact]
    public void UpdateCheckSetting()
    {
        Assert.True(new AppSettings().CheckForUpdates);
        var s = AppSettings.Parse("""{"checkForUpdates":false}""", Assert.Fail);
        Assert.False(s.CheckForUpdates);
    }
}
