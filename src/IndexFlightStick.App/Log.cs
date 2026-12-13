namespace IndexFlightStick;

static class Log
{
    static readonly object Gate = new();

    public static string DirectoryPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "IndexFlightStick");

    public static string FilePath { get; } = Path.Combine(DirectoryPath, "log.txt");

    public static void Write(string message)
    {
        var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {message}";
        lock (Gate)
        {
            try
            {
                Directory.CreateDirectory(DirectoryPath);
                var info = new FileInfo(FilePath);
                if (info.Exists && info.Length > 200_000)
                    File.WriteAllText(FilePath, "");
                File.AppendAllText(FilePath, line + Environment.NewLine);
            }
            catch
            {
                // Logging must not take down the feed thread.
            }
        }
    }
}
