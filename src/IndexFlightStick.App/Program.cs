namespace IndexFlightStick;

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        using var instance = new Mutex(true, @"Local\IndexFlightStick", out bool created);
        if (!created)
        {
            MessageBox.Show(
                "Index Flight Stick is already running.\n\nClick its icon in the notification area. If you do not see it, click the arrow by the clock.",
                "Index Flight Stick");
            return;
        }

        var store = new ConfigStore();
        var config = store.Load();
        if (store.LastError != null)
            Log.Write("Config was reset because it could not be read: " + store.LastError);
        Log.Write(store.CreatedNew ? "Started with default settings." : "Started.");

        using var feed = new FeedService(config);
        feed.Start();
        bool show = store.CreatedNew && !args.Any(arg => arg.Equals("--background", StringComparison.OrdinalIgnoreCase));
        Application.Run(new TrayContext(feed, store, show));
    }
}
