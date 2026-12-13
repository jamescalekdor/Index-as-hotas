using System.Text.Json;
using System.Text.Json.Serialization;

namespace IndexFlightStick;

public sealed class ConfigStore
{
    public static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    public ConfigStore(string? path = null)
    {
        Path = path ?? DefaultPath;
    }

    public static string DefaultPath => System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "IndexFlightStick",
        "config.json");

    public string Path { get; }
    public bool CreatedNew { get; private set; }
    public string? LastError { get; private set; }

    public AppConfig Load()
    {
        if (!File.Exists(Path))
        {
            CreatedNew = true;
            var created = AppConfig.CreateDefault();
            Save(created);
            return created;
        }

        try
        {
            var json = File.ReadAllText(Path);
            var config = JsonSerializer.Deserialize<AppConfig>(json, Options) ?? AppConfig.CreateDefault();
            bool missingFaces = config.FaceButtons == null || config.FaceButtons.Count == 0;
            config = config.Normalize();
            if (missingFaces)
                Save(config);
            return config;
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
            try
            {
                File.Copy(Path, Path + ".bad", true);
            }
            catch
            {
                // Keeping the broken file is enough if the backup copy fails.
            }

            var fresh = AppConfig.CreateDefault();
            Save(fresh);
            return fresh;
        }
    }

    public void Save(AppConfig config)
    {
        var directory = System.IO.Path.GetDirectoryName(Path);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);
        var json = JsonSerializer.Serialize(config.Normalize(), Options);
        var temp = Path + ".tmp";
        File.WriteAllText(temp, json);
        File.Move(temp, Path, true);
    }
}
