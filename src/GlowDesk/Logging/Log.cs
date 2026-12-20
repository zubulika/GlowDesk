static class Log
{
    public static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GlowDesk");
    public static readonly string Folder = Path.Combine(Root, "logs");
    public static void Write(object message)
    {
        lock (Folder)
            try
            {
                Directory.CreateDirectory(Folder);
                var file = Path.Combine(Folder, "glowdesk.log");
                if (File.Exists(file) && new FileInfo(file).Length > 1048576)
                {
                    var s = File.ReadAllText(file);
                    File.WriteAllText(file, s[(s.Length / 2)..]);
                }
                File.AppendAllText(file, $"{DateTime.Now:O} {message}\n");
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
    }
}
