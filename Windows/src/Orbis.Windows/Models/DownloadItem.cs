using CommunityToolkit.Mvvm.ComponentModel;

namespace Orbis.Windows.Models;

/// <summary>One tracked download (WebView2 DownloadOperation).</summary>
public sealed partial class DownloadItem : ObservableObject
{
    public string FileName { get; set; } = "download";
    public string Path { get; set; } = string.Empty;
    [ObservableProperty] private long _totalBytes;
    [ObservableProperty] private long _bytesReceived;
    [ObservableProperty] private string _state = "InProgress";

    public double Progress => TotalBytes > 0 ? (double)BytesReceived / TotalBytes : 0;
}