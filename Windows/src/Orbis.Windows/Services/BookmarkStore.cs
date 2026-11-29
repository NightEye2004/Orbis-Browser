using System.Collections.ObjectModel;
using System.Linq;
using Orbis.Windows.Models;

namespace Orbis.Windows.Services;

/// <summary>Local bookmarks (observable so the UI updates live).</summary>
public sealed class BookmarkStore
{
    private readonly string _path = JsonStore.AppData("bookmarks.json");

    public ObservableCollection<Bookmark> Items { get; } = new();

    public BookmarkStore()
    {
        var loaded = JsonStore.Load(_path, new System.Collections.Generic.List<Bookmark>());
        foreach (var b in loaded) Items.Add(b);
    }

    public bool Add(string url, string title)
    {
        if (string.IsNullOrEmpty(url) || url.StartsWith("about:")) return false;
        if (Items.Any(b => b.Url == url)) return false;
        Items.Add(new Bookmark(url, title));
        Persist();
        return true;
    }

    public void Remove(string url)
    {
        var item = Items.FirstOrDefault(b => b.Url == url);
        if (item is null) return;
        Items.Remove(item);
        Persist();
    }

    public bool Contains(string url) => Items.Any(b => b.Url == url);

    private void Persist() => JsonStore.Save(_path, Items.ToList());
}