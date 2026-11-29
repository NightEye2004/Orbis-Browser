using Orbis.Windows.Models;

namespace Orbis.Windows.Services;

/// <summary>Persisted user settings (theme, search engine, home, restore).</summary>
public sealed class SettingsStore
{
    private readonly string _path = JsonStore.AppData("settings.json");
    private readonly object _gate = new();

    public Settings Settings { get; private set; } = new();

    public SettingsStore()
    {
        Settings = JsonStore.Load(_path, new Settings());
    }

    public void Update(Settings settings)
    {
        lock (_gate)
        {
            Settings = settings;
            JsonStore.Save(_path, settings);
        }
    }
}