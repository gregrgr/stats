using System.Text.Json;
using System.Text.Json.Serialization;

namespace Stats.Core.Settings;

public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly object _lock = new();
    public string FilePath { get; }
    public AppSettings Current { get; private set; }

    public event Action? Changed;

    public SettingsStore(string? customPath = null)
    {
        FilePath = customPath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "StatsWindows",
            "settings.json"
        );
        Current = LoadInternal();
    }

    private AppSettings LoadInternal()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var json = File.ReadAllText(FilePath);
                var loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                if (loaded is not null)
                {
                    loaded.EnsureAllModules();
                    return loaded;
                }
            }
        }
        catch
        {
            // Fall back to defaults on corrupted config
        }
        return AppSettings.CreateDefault();
    }

    public void Save()
    {
        lock (_lock)
        {
            var dir = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);
            var json = JsonSerializer.Serialize(Current, JsonOptions);
            File.WriteAllText(FilePath, json);
        }
        Changed?.Invoke();
    }

    public void NotifyChanged() => Save();

    public void ExportTo(string path)
    {
        lock (_lock)
        {
            var json = JsonSerializer.Serialize(Current, JsonOptions);
            File.WriteAllText(path, json);
        }
    }

    public bool ImportFrom(string path)
    {
        try
        {
            var json = File.ReadAllText(path);
            var loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
            if (loaded is null) return false;
            loaded.EnsureAllModules();
            lock (_lock)
            {
                Current = loaded;
            }
            Save();
            return true;
        }
        catch
        {
            return false;
        }
    }

    public void Reset()
    {
        lock (_lock)
        {
            Current = AppSettings.CreateDefault();
            Current.FirstRunCompleted = true;
        }
        Save();
    }
}
