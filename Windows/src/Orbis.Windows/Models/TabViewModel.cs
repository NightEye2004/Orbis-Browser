using System;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Orbis.Windows.Web;

namespace Orbis.Windows.Models;

/// <summary>
/// One open page. Holds the observable chrome state plus a lazily-created
/// <see cref="WebViewHost"/> (the windowed CoreWebView2Controller wrapper).
/// </summary>
public sealed partial class TabViewModel : ObservableObject
{
    public Guid Id { get; } = Guid.NewGuid();

    [ObservableProperty] private string _title = "New Tab";
    [ObservableProperty] private string _url = "about:blank";
    [ObservableProperty] private ImageSource? _favicon;
    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private bool _canGoBack;
    [ObservableProperty] private bool _canGoForward;
    [ObservableProperty] private bool _isPrivate;
    [ObservableProperty] private Guid _spaceId = Space.Default.Id;
    [ObservableProperty] private bool _isPlayingAudio;
    [ObservableProperty] private bool _isMuted;
    [ObservableProperty] private Visibility _audioIconVisibility = Visibility.Collapsed;
    [ObservableProperty] private bool _isTranslated;

    public string MuteGlyph => IsMuted ? "\uE74F" : "\uE767";

    partial void OnIsMutedChanged(bool value) => OnPropertyChanged(nameof(MuteGlyph));

    public WebViewHost? Host { get; set; }

    public bool IsBlank => string.IsNullOrEmpty(Url) || Url == "about:blank";
}