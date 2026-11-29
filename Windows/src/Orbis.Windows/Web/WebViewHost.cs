using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Windows.Storage.Pickers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.Web.WebView2.Core;
using Orbis.Windows.Services;

namespace Orbis.Windows.Web;

/// <summary>
/// Per-tab WebView host using the WinUI 3 XAML WebView2 control (reliable input,
/// scrolling, and multi-tab rendering). Profile/private selection is a later
/// refinement; all tabs use the default profile for now.
/// </summary>
public sealed class WebViewHost : IAsyncDisposable
{
    private readonly Panel _placeholder;
    private readonly AdBlockService _adblock;
    private readonly DownloadStore _downloads;
    private readonly Window _window;
    private Microsoft.UI.Xaml.Controls.WebView2? _control;
    private CoreWebView2? _core;

    public WebViewHost(Window window, Panel placeholder, AdBlockService adblock, DownloadStore downloads)
    {
        _placeholder = placeholder;
        _adblock = adblock;
        _downloads = downloads;
        _window = window;
    }

    public CoreWebView2 Core => _core ?? throw new InvalidOperationException("WebView not created.");
    public Microsoft.UI.Xaml.Controls.WebView2? Control => _control;

    public event EventHandler? Created;

    public event EventHandler<string>? TitleChanged;
    public event EventHandler<string>? UrlChanged;
    public event EventHandler<bool>? LoadingChanged;
    public event EventHandler<CoreWebView2NewWindowRequestedEventArgs>? NewWindowRequested;
    public event EventHandler? HistoryChanged;
    public event EventHandler<bool>? AudioPlayingChanged;
    public event EventHandler<ImageSource>? FaviconChanged;
    public event EventHandler? Navigated;

    public async Task CreateAsync(string profileName, bool inPrivate)
    {
        var env = await EnvironmentProvider.GetAsync();
        _control = new Microsoft.UI.Xaml.Controls.WebView2();
        _placeholder.Children.Add(_control);
        await _control.EnsureCoreWebView2Async(env);

        _core = _control.CoreWebView2;
        _core.Settings.AreBrowserAcceleratorKeysEnabled = false;
        _core.Settings.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/158.0.0.0 Safari/537.36";
        _core.Settings.IsSwipeNavigationEnabled = false;
        _adblock.Attach(_core, env);

        _core.NavigationStarting += (_, e) => LoadingChanged?.Invoke(this, true);
        _core.NavigationCompleted += (_, e) =>
        {
            LoadingChanged?.Invoke(this, false);
            HistoryChanged?.Invoke(this, EventArgs.Empty);
            UrlChanged?.Invoke(this, _core.Source);
            Navigated?.Invoke(this, EventArgs.Empty);
        };
        _core.SourceChanged += (_, _) => UrlChanged?.Invoke(this, _core.Source);
        _core.DocumentTitleChanged += (_, _) => TitleChanged?.Invoke(this, _core.DocumentTitle);
        _core.HistoryChanged += (_, _) => HistoryChanged?.Invoke(this, EventArgs.Empty);
        _core.IsDocumentPlayingAudioChanged += (_, _) => AudioPlayingChanged?.Invoke(this, _core.IsDocumentPlayingAudio);
        _core.FaviconChanged += async (_, _) =>
        {
            try
            {
                var stream = await _core.GetFaviconAsync(CoreWebView2FaviconImageFormat.Png);
                if (stream is null) return;
                var bmp = new BitmapImage();
                await bmp.SetSourceAsync(stream);
                FaviconChanged?.Invoke(this, bmp);
            }
            catch { }
        };

        _core.NewWindowRequested += (_, e) =>
        {
            e.Handled = true;
            NewWindowRequested?.Invoke(this, e);
        };

        _core.DownloadStarting += (_, e) =>
        {
            Log.Write("DownloadStarting " + e.DownloadOperation.Uri);
            if (e.DownloadOperation.Uri.Contains("permanently-removed.invalid", StringComparison.OrdinalIgnoreCase))
            {
                Log.Write("Download blocked by store (permanently-removed)");
                e.Cancel = true;
                DownloadFallback(e.DownloadOperation.Uri);
                return;
            }
            e.Handled = true;
            try
            {
                var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Search", "downloads");
                Directory.CreateDirectory(dir);
                var op = e.DownloadOperation;
                var path = Path.Combine(dir, "dl-" + Guid.NewGuid().ToString("N"));
                e.ResultFilePath = path;

                var item = new Models.DownloadItem { FileName = "download", Path = path };
                item.TotalBytes = (long)op.TotalBytesToReceive;
                item.BytesReceived = (long)op.BytesReceived;
                op.BytesReceivedChanged += (_, _) =>
                {
                    item.BytesReceived = (long)op.BytesReceived;
                    item.TotalBytes = (long)op.TotalBytesToReceive;
                };
                op.StateChanged += (_, _) =>
                {
                    item.State = op.State.ToString();
                    if (op.State == CoreWebView2DownloadState.Completed)
                    {
                        PromptSave(path, item);
                    }
                };
                _downloads.Items.Add(item);
            }
            catch { e.Cancel = true; Log.Write("Download setup failed"); }
        };

        Log.Write($"WebView created (profile={profileName}, inPrivate={inPrivate})");
        Created?.Invoke(this, EventArgs.Empty);
    }

    private async Task DownloadFallback(string uri)
    {
        try
        {
            var target = uri.Replace("https://permanently-removed.invalid/", "https://clients2.google.com/service/update2/crx/");
            using var client = new System.Net.Http.HttpClient();
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/158.0.0.0 Safari/537.36");
            var data = await client.GetByteArrayAsync(target);
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Search", "downloads");
            Directory.CreateDirectory(dir);
            var path = Path.Combine(dir, "dl-" + Guid.NewGuid().ToString("N"));
            await File.WriteAllBytesAsync(path, data);
            var item = new Models.DownloadItem
            {
                FileName = "extension.crx",
                Path = path,
                TotalBytes = data.Length,
                BytesReceived = data.Length,
                State = "Completed"
            };
            _downloads.Items.Add(item);
            Log.Write("Fallback download " + data.Length + " bytes");
            PromptSave(path, item);
        }
        catch (Exception ex) { Log.Write("Fallback failed: " + ex.Message); }
    }

    private void PromptSave(string path, Models.DownloadItem item)
    {
        _window.DispatcherQueue.TryEnqueue(async () =>
        {
            try
            {
                var picker = new FileSavePicker();
                picker.SuggestedFileName = item.FileName;
                picker.SuggestedStartLocation = PickerLocationId.Downloads;
                picker.FileTypeChoices.Add("Files", new List<string>
                {
                    ".jpg", ".jpeg", ".png", ".gif", ".webp", ".bmp", ".svg", ".ico",
                    ".pdf", ".zip", ".rar", ".7z", ".tar", ".gz", ".exe", ".msi", ".crx", ".apk", ".iso",
                    ".mp3", ".wav", ".flac", ".ogg", ".m4a", ".aac",
                    ".mp4", ".mkv", ".mov", ".avi", ".webm",
                    ".txt", ".csv", ".json", ".xml", ".html", ".htm", ".css", ".js", ".py", ".cs", ".java",
                    ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".epub", ".bin"
                });
                var hwnd = Microsoft.UI.Win32Interop.GetWindowFromWindowId(_window.AppWindow.Id);
                WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);
                var file = await picker.PickSaveFileAsync();
                if (file is null) return;
                File.Move(path, file.Path, true);
                item.FileName = file.Name;
                item.Path = file.Path;
                Log.Write("Saved download to " + file.Path);
            }
            catch (Exception ex) { Log.Write("Save picker failed: " + ex.Message); }
        });
    }

    public void UpdateLayout()
    {
        if (_control is null) return;
        try
        {
            var w = _placeholder.ActualWidth;
            var h = _placeholder.ActualHeight;
            if (w > 0 && h > 0)
            {
                _control.Width = w;
                _control.Height = h;
            }
        }
        catch { }
    }

    public void SetVisible(bool visible)
    {
        if (_control is not null) _control.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
    }

    public void Resume() { _core?.Resume(); SetVisible(true); }

    public async Task<bool> TrySuspendAsync()
    {
        if (_core is null) return false;
        SetVisible(false);
        try { return await _core.TrySuspendAsync(); }
        catch { return false; }
    }

    public void Stop()
    {
        try { _core?.Stop(); } catch { }
        try { _ = _core?.ExecuteScriptAsync("document.querySelectorAll('audio,video').forEach(function(m){m.pause();});"); } catch { }
    }

    public void MoveFocus() => _control?.Focus(FocusState.Programmatic);

    public void Navigate(string url) { _core?.Navigate(url); Log.Write("Navigate " + url); }
    public void GoBack() { if (_core?.CanGoBack == true) _core.GoBack(); }
    public void GoForward() { if (_core?.CanGoForward == true) _core.GoForward(); }
    public void Reload() => _core?.Reload();
    public void ToggleMute() => IsMuted = !IsMuted;
    public bool IsMuted { get => _core?.IsMuted ?? false; set { if (_core is not null) _core.IsMuted = value; } }

    public ValueTask DisposeAsync()
    {
        try { _core?.Stop(); } catch { }
        try { _ = _core?.ExecuteScriptAsync("document.querySelectorAll('audio,video').forEach(function(m){m.pause();});"); } catch { }
        var control = _control;
        _control = null;
        _core = null;
        if (control is not null)
        {
            try { _placeholder.Children.Remove(control); } catch { }
        }
        return ValueTask.CompletedTask;
    }
}