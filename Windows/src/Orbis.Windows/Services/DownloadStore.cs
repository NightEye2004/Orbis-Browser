using System.Collections.ObjectModel;
using Orbis.Windows.Models;

namespace Orbis.Windows.Services;

/// <summary>Tracks in-flight and completed downloads for the downloads panel.</summary>
public sealed class DownloadStore
{
    public ObservableCollection<DownloadItem> Items { get; } = new();
}