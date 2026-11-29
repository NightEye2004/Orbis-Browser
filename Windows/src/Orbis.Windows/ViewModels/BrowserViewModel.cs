using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.Web.WebView2.Core;
using Orbis.Windows.Models;
using Orbis.Windows.Services;
using Orbis.Windows.Web;

namespace Orbis.Windows.ViewModels;

/// <summary>Owns the open tabs, spaces, and the active page. One per window.</summary>
public sealed partial class BrowserViewModel : ObservableObject
{
    private readonly Window _window;
    private readonly Panel _placeholder;
    private readonly SettingsStore _settings;
    private readonly SessionStore _session;
    private readonly HistoryStore _history;
    private readonly BookmarkStore _bookmarks;
    private readonly AdBlockService _adblock;
    private readonly DownloadStore _downloads;
    private readonly SemaphoreSlim _selectGate = new(1, 1);

    /// <summary>Set by the view to prompt for a user-initiated popup. Returns true to allow.</summary>
    public Func<string, Task<bool>>? PopupPrompt { get; set; }

    public ObservableCollection<TabViewModel> Tabs { get; } = new();
    public ObservableCollection<TabViewModel> SpaceTabs { get; } = new();
    public ObservableCollection<Space> Spaces { get; } = new();
    public ObservableCollection<Shortcut> Shortcuts { get; } = new();
    public ObservableCollection<Suggestion> Suggestions { get; } = new();

    [ObservableProperty] private TabViewModel? _activeTab;
    [ObservableProperty] private Space? _activeSpace;
    [ObservableProperty] private string _address = string.Empty;

    public BrowserViewModel(Window window, Panel placeholder,
        SettingsStore settings, SessionStore session, HistoryStore history, BookmarkStore bookmarks,
        AdBlockService adblock, DownloadStore downloads)
    {
        _window = window;
        _placeholder = placeholder;
        _settings = settings;
        _session = session;
        _history = history;
        _bookmarks = bookmarks;
        _adblock = adblock;
        _downloads = downloads;

        Spaces.Add(Space.Default);
        ActiveSpace = Space.Default;
        foreach (var s in _settings.Settings.Shortcuts) Shortcuts.Add(s);
    }

    public void RestoreOrStart()
    {
        var data = _settings.Settings.RestoreSession ? _session.Data : new SessionData();
        if (data.Tabs.Count == 0)
        {
            NewTab();
            return;
        }
        foreach (var t in data.Tabs)
        {
            var tab = new TabViewModel { Url = t.Url, Title = t.Title, IsPrivate = t.IsPrivate, SpaceId = ActiveSpace!.Id };
            Tabs.Add(tab);
        }
        RebuildSpaceTabs();
        ActiveTab = SpaceTabs.FirstOrDefault();
    }

    public void NewSpace()
    {
        var name = $"Space {Spaces.Count + 1}";
        var space = new Space(Guid.NewGuid(), name, "Profile-" + Guid.NewGuid().ToString("N")[..8]);
        Spaces.Add(space);
        ActiveSpace = space;
    }

    public void RemoveSpace(Space space)
    {
        if (Spaces.Count <= 1) return;
        foreach (var t in Tabs.Where(t => t.SpaceId == space.Id).ToList()) CloseTab(t);
        Spaces.Remove(space);
        if (ActiveSpace == space) ActiveSpace = Spaces[0];
    }

    public void NewTab(string? url = null, bool isPrivate = false)
    {
        var tab = new TabViewModel { Url = url ?? _settings.Settings.HomeUrl, SpaceId = ActiveSpace?.Id ?? Space.Default.Id, IsPrivate = isPrivate };
        Tabs.Add(tab);
        SpaceTabs.Add(tab);
        ActiveTab = tab;
        Address = tab.Url;
        Log.Write($"NewTab {tab.Url} private={isPrivate}");
    }

    public void CloseTab(TabViewModel tab)
    {
        var index = Tabs.IndexOf(tab);
        if (index < 0) return;
        var sIndex = SpaceTabs.IndexOf(tab);
        tab.Host?.Stop();
        _ = tab.Host?.DisposeAsync();
        Tabs.RemoveAt(index);
        SpaceTabs.Remove(tab);
        if (ActiveTab == tab)
            ActiveTab = SpaceTabs.Count == 0 ? null : SpaceTabs[Math.Min(sIndex, SpaceTabs.Count - 1)];
        SaveSession();
    }

    public void ToggleBookmark()
    {
        var tab = ActiveTab;
        if (tab is null || tab.IsBlank) return;
        if (_bookmarks.Contains(tab.Url)) _bookmarks.Remove(tab.Url);
        else _bookmarks.Add(tab.Url, tab.Title);
    }

    public bool IsActiveBookmarked => ActiveTab is { } t && !t.IsBlank && _bookmarks.Contains(t.Url);

    partial void OnActiveSpaceChanged(Space? value)
    {
        RebuildSpaceTabs();
        ActiveTab = SpaceTabs.FirstOrDefault();
    }

    private void RebuildSpaceTabs()
    {
        SpaceTabs.Clear();
        if (ActiveSpace is null) return;
        foreach (var t in Tabs.Where(t => t.SpaceId == ActiveSpace.Id)) SpaceTabs.Add(t);
    }

    partial void OnActiveTabChanged(TabViewModel? value)
    {
        if (value is not null) Address = value.Url;
        _ = SelectAsync(value);
    }

    private async Task SelectAsync(TabViewModel? tab)
    {
        await _selectGate.WaitAsync();
        try { await SelectCoreAsync(tab); }
        finally { _selectGate.Release(); }
    }

    private async Task SelectCoreAsync(TabViewModel? tab)
    {
        foreach (var t in Tabs)
        {
            t.Host?.SetVisible(false);
            if (t != tab) _ = t.Host?.TrySuspendAsync(); // best-effort sleep for inactive tabs
        }
        if (tab is null) return;

        if (tab.Host is null)
        {
            var profile = tab.IsPrivate ? "priv-" + tab.Id.ToString("N") : "Default";
            var host = new WebViewHost(_window, _placeholder, _adblock, _downloads);
            tab.Host = host;
            Wire(tab, host);
            try
            {
                await host.CreateAsync(profile, tab.IsPrivate);
            }
            catch (Exception ex)
            {
                tab.Title = "WebView2 unavailable";
                tab.Url = "about:blank";
                Log.Write("WebView2 init failed: " + ex);
                return;
            }
            if (_settings.Settings.Theme == "Light") host.Core.Profile.PreferredColorScheme = CoreWebView2PreferredColorScheme.Light;
            else if (_settings.Settings.Theme == "Dark") host.Core.Profile.PreferredColorScheme = CoreWebView2PreferredColorScheme.Dark;
            if (!tab.IsBlank) host.Navigate(tab.Url);
        }

        tab.Host!.Resume();
        tab.Host.UpdateLayout();
        tab.Host.MoveFocus();
        Address = tab.Url;
    }

    private void Wire(TabViewModel tab, WebViewHost host)
    {
        host.TitleChanged += (_, title) => tab.Title = string.IsNullOrEmpty(title) ? "New Tab" : title;
        host.UrlChanged += (_, url) => { tab.Url = url; if (tab == ActiveTab) Address = url; OnPropertyChanged(nameof(IsActiveBookmarked)); };
        host.LoadingChanged += (_, loading) => tab.IsLoading = loading;
        host.AudioPlayingChanged += (_, playing) => { tab.IsPlayingAudio = playing; tab.AudioIconVisibility = playing ? Visibility.Visible : Visibility.Collapsed; };
        host.FaviconChanged += (_, img) => tab.Favicon = img;
        host.Navigated += (_, _) => { _ = MaybeTranslateAsync(tab, host); _ = MaybeYouTubeAsync(tab, host); };
        host.HistoryChanged += (_, _) =>
        {
            tab.CanGoBack = host.Core.CanGoBack;
            tab.CanGoForward = host.Core.CanGoForward;
            if (tab == ActiveTab && !tab.IsBlank) _history.Add(tab.Url, tab.Title);
            SaveSession();
        };
        host.NewWindowRequested += async (_, e) =>
        {
            if (!e.IsUserInitiated || string.IsNullOrEmpty(e.Uri)) return;
            if (PopupPrompt is null) { NewTab(e.Uri); return; }
            if (await PopupPrompt(e.Uri)) NewTab(e.Uri);
        };
    }

    public void Navigate(string input)
    {
        var tab = ActiveTab;
        if (tab is null) { NewTab(input); return; }
        var url = Resolve(input);
        tab.Url = url;
        Address = url;
        if (tab.Host is null) _ = SelectAsync(tab);
        else tab.Host.Navigate(url);
    }

    public void Back() => ActiveTab?.Host?.GoBack();
    public void Forward() => ActiveTab?.Host?.GoForward();
    public void Reload() => ActiveTab?.Host?.Reload();
    public void Home() => Navigate(_settings.Settings.HomeUrl);

    public string Resolve(string input)
    {
        input = input.Trim();
        if (input.Length == 0) return "about:blank";
        if (input.StartsWith("about:", StringComparison.OrdinalIgnoreCase)) return input;
        var hasSpace = input.IndexOf(' ') >= 0;
        var looksHost = input.Contains('.') && !input.EndsWith(".");
        if (hasSpace || !looksHost)
        {
            var template = _settings.Settings.SearchEngine;
            if (template.Contains("%s", StringComparison.Ordinal)) template = template.Replace("%s", "{0}");
            if (!template.Contains("{0}", StringComparison.Ordinal)) template += (template.Contains('?') ? "&" : "?") + "q={0}";
            return string.Format(template, Uri.EscapeDataString(input));
        }
        return input.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
               input.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            ? input
            : "https://" + input;
    }

    public void SaveSession()
    {
        var data = new SessionData();
        foreach (var t in Tabs)
        {
            if (t.IsPrivate) continue; // never persist private tabs
            data.Tabs.Add(new SessionTab(t.Url, t.Title, t.IsPrivate));
        }
        data.ActiveUrl = ActiveTab?.IsPrivate == true ? null : ActiveTab?.Url;
        _session.Save(data);
    }

    public async Task ClearSiteDataAsync(TabViewModel tab)
    {
        if (tab.Host is null) return;
        try
        {
            var now = DateTimeOffset.UtcNow;
            await tab.Host.Core.Profile.ClearBrowsingDataAsync(CoreWebView2BrowsingDataKinds.AllSite, now.AddDays(-365), now);
            Log.Write("Cleared site data: " + tab.Url);
        }
        catch (Exception ex) { Log.Write("Clear site data failed: " + ex.Message); }
    }

    public void SetAdBlock(bool on) => _adblock.SetEnabled(on);

    public void ToggleBookmarkFor(TabViewModel tab)
    {
        if (tab.IsBlank) return;
        if (_bookmarks.Contains(tab.Url)) _bookmarks.Remove(tab.Url);
        else _bookmarks.Add(tab.Url, tab.Title);
    }

    public void UpdateSuggestions(string text)
    {
        Suggestions.Clear();
        if (string.IsNullOrWhiteSpace(text)) return;
        var q = text.Trim();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var b in _bookmarks.Items)
        {
            if ((b.Title.Contains(q, StringComparison.OrdinalIgnoreCase) || b.Url.Contains(q, StringComparison.OrdinalIgnoreCase)) && seen.Add(b.Url))
                Suggestions.Add(new Suggestion(b.Title, b.Url));
            if (Suggestions.Count >= 6) return;
        }
        foreach (var h in _history.Entries)
        {
            if ((h.Title.Contains(q, StringComparison.OrdinalIgnoreCase) || h.Url.Contains(q, StringComparison.OrdinalIgnoreCase)) && seen.Add(h.Url))
                Suggestions.Add(new Suggestion(h.Title, h.Url));
            if (Suggestions.Count >= 6) return;
        }
    }

    public void RemoveSuggestion(Suggestion s)
    {
        _history.Remove(s.Url);
        _bookmarks.Remove(s.Url);
        Suggestions.Remove(s);
    }

    public void AddShortcut(string title, string url, string? iconUrl = null)
    {
        if (string.IsNullOrWhiteSpace(url)) return;
        string u;
        try { u = Resolve(url); } catch { return; }
        var t = string.IsNullOrWhiteSpace(title) ? new Uri(u).Host : title.Trim();
        var list = _settings.Settings.Shortcuts.ToList();
        if (list.Count >= 20) list.RemoveAt(list.Count - 1);
        list.Add(new Shortcut(t, u, string.IsNullOrWhiteSpace(iconUrl) ? null : iconUrl.Trim()));
        SaveShortcuts(list);
    }

    public void RemoveShortcut(Shortcut shortcut)
    {
        var list = _settings.Settings.Shortcuts.ToList();
        list.RemoveAll(s => s.Url == shortcut.Url);
        SaveShortcuts(list);
    }

    private void SaveShortcuts(List<Shortcut> list)
    {
        var s = _settings.Settings;
        _settings.Update(new Settings
        {
            Theme = s.Theme, SearchEngine = s.SearchEngine, HomeUrl = s.HomeUrl,
            RestoreSession = s.RestoreSession, AdBlockEnabled = s.AdBlockEnabled,
            AutoTranslate = s.AutoTranslate, FontFamily = s.FontFamily, FontSize = s.FontSize,
            CornerRadius = s.CornerRadius, Shortcuts = list,
        });
        Shortcuts.Clear();
        foreach (var item in list) Shortcuts.Add(item);
    }

    private async Task MaybeYouTubeAsync(TabViewModel tab, WebViewHost host)
    {
        if (!tab.Url.Contains("youtube.com/watch", StringComparison.OrdinalIgnoreCase)) return;
        const string script = @"(function(){setTimeout(function(){try{var p=document.getElementById('movie_player');if(p&&p.setPlaybackQualityRange)p.setPlaybackQualityRange(1080,1080);if(window.yt&&yt.player){try{yt.player.unloadModule('captions');}catch(e){}}var v=document.querySelector('video');if(v){v.playbackRate=1;}}catch(e){}},1500);})();";
        try { await host.Core.ExecuteScriptAsync(script); } catch { }
    }

    private async Task MaybeTranslateAsync(TabViewModel tab, WebViewHost host)
    {
        if (!_settings.Settings.AutoTranslate || tab.IsTranslated) return;
        var url = tab.Url;
        if (string.IsNullOrEmpty(url) || url.StartsWith("about:", StringComparison.OrdinalIgnoreCase) ||
            url.StartsWith("file:", StringComparison.OrdinalIgnoreCase)) return;
        if (url.Contains("translate.google.", StringComparison.OrdinalIgnoreCase)) { tab.IsTranslated = true; return; }
        string lang;
        try { lang = (await host.Core.ExecuteScriptAsync("document.documentElement.lang||''")).Trim('"'); }
        catch { return; }
        if (lang.Length == 0 || lang.StartsWith("en", StringComparison.OrdinalIgnoreCase)) return;
        tab.IsTranslated = true;
        host.Navigate("https://translate.google.com/translate?sl=auto&tl=en&u=" + Uri.EscapeDataString(url));
    }

    public async Task ClearBrowsingDataAsync()
    {
        foreach (var t in Tabs)
        {
            try { await t.Host!.Core.Profile.ClearBrowsingDataAsync(CoreWebView2BrowsingDataKinds.AllProfile); }
            catch { }
        }
        _history.Clear();
    }
}