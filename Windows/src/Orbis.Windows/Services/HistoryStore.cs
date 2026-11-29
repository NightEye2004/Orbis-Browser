using System.Collections.ObjectModel;
using System.Linq;
using Orbis.Windows.Models;

namespace Orbis.Windows.Services;

/// <summary>Local browsing history (observable, newest first, capped).</summary>
public sealed class HistoryStore
{
    private const int Cap = 5000;
    private readonly string _path = JsonStore.AppData("history.json");

    public ObservableCollection<HistoryEntry> Entries { get; } = new();

    public HistoryStore()
    {
        var loaded = JsonStore.Load(_path, new System.Collections.Generic.List<HistoryEntry>());
        foreach (var e in loaded) Entries.Add(e);
    }

    public void Add(string url, string title)
    {
        if (string.IsNullOrEmpty(url) || url.StartsWith("about:")) return;
        Entries.Insert(0, new HistoryEntry(url, title, System.DateTimeOffset.UtcNow));
        while (Entries.Count > Cap) Entries.RemoveAt(Entries.Count - 1);
        Persist();
    }

    public void Clear()
    {
        Entries.Clear();
        Persist();
    }

    public void Remove(string url)
    {
        var item = Entries.FirstOrDefault(e => e.Url == url);
        if (item is null) return;
        Entries.Remove(item);
        Persist();
    }

    private void Persist() => JsonStore.Save(_path, Entries.ToList());
}