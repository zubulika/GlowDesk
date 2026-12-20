using Microsoft.Win32;
static class StartupRegistration
{
    const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public static bool Enabled => Registry.CurrentUser.OpenSubKey(Key)?.GetValue("GlowDesk") != null;
    public static void Set(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(Key);
        if (enabled)
            key.SetValue("GlowDesk", $"\"{Environment.ProcessPath}\"");
        else
            key.DeleteValue("GlowDesk", false);
    }
}
