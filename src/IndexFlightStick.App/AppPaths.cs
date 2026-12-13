namespace IndexFlightStick;

static class AppPaths
{
    public const string InstallerName = "vJoySetup_v2.2.2.0_Win10_Win11.exe";
    public const string InstallerSha256 = "EF569A3105CD301B89580F18F60C66B339E95296ACF2C0DFCAF4B4BBF8AB68FE";
    public const string InstallerUrl = "https://github.com/BrunnerInnovation/vJoy/releases/download/v2.2.2.0/vJoySetup_v2.2.2.0_Win10_Win11.exe";

    public static string? FindInstaller()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (var i = 0; i < 8 && dir != null; i++, dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "redist", InstallerName);
            if (File.Exists(candidate))
                return candidate;
        }

        return null;
    }

    public static string? FindVrStartup()
    {
        var direct = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            "Steam", "steamapps", "common", "SteamVR", "bin", "win64", "vrstartup.exe");
        if (File.Exists(direct))
            return direct;

        var paths = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "openvr", "openvrpaths.vrpath");
        if (!File.Exists(paths))
            return null;

        foreach (var line in File.ReadAllLines(paths))
        {
            var trimmed = line.Trim().Trim(',').Trim('"').Replace(@"\\", @"\");
            if (!trimmed.Contains("SteamVR", StringComparison.OrdinalIgnoreCase))
                continue;
            var exe = Path.Combine(trimmed, "bin", "win64", "vrstartup.exe");
            if (File.Exists(exe))
                return exe;
        }

        return null;
    }

    public static string? FindVJoyConfig()
    {
        var roots = new[]
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "vJoy"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "vJoy"),
        };
        string[] names = ["vJoyConf.exe", "vJoyConfig.exe"];
        foreach (var root in roots)
        {
            foreach (var name in names)
            {
                var direct = Path.Combine(root, name);
                if (File.Exists(direct))
                    return direct;
                var nested = Path.Combine(root, "x64", name);
                if (File.Exists(nested))
                    return nested;
            }
        }

        return null;
    }

    public static string? FindInstalledVJoyDll()
    {
        var path = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            "vJoy", "x64", "vJoyInterface.dll");
        return File.Exists(path) ? path : null;
    }
}
