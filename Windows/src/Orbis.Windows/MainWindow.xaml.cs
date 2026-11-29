using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Documents;
using Orbis.Windows.Models;
using Orbis.Windows.Services;
using Orbis.Windows.ViewModels;
using Orbis.Windows.Web;
using Windows.Foundation;
using Windows.Storage.Pickers;
using Windows.System;

namespace Orbis.Windows;

public sealed partial class MainWindow : Window
{
    private readonly SettingsStore _settings;
    private readonly HistoryStore _history;
    private readonly BookmarkStore _bookmarks;
    private readonly DownloadStore _downloads;
    private readonly AdBlockService _adblock;
    private readonly BrowserViewModel _vm;
    private bool _loaded;
    private bool _fullScreen;
    private bool _suppressSuggest;
    private bool _sidebarOpen = true;

    public MainWindow(SettingsStore settings, SessionStore session, HistoryStore history, BookmarkStore bookmarks,
        AdBlockService adblock, DownloadStore downloads)
    {
        this.InitializeComponent();
        _settings = settings;
        _history = history;
        _bookmarks = bookmarks;
        _downloads = downloads;
        _adblock = adblock;

        _vm = new BrowserViewModel(this, WebViewPlaceholder, settings, session, history, bookmarks, adblock, downloads);
        _vm.PropertyChanged += OnViewModelPropertyChanged;

        TabList.ItemsSource = _vm.SpaceTabs;
        _vm.SetAdBlock(settings.Settings.AdBlockEnabled);

        ApplyTheme();
        RebuildShortcuts();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_loaded) return;
        _loaded = true;
        Log.Write("MainWindow loaded");
        try
        {
            var tb = this.AppWindow.TitleBar;
            tb.BackgroundColor = Colors.Transparent;
            tb.ButtonBackgroundColor = Colors.Transparent;
            tb.ButtonInactiveBackgroundColor = Colors.Transparent;
        }
        catch { }
        WebViewPlaceholder.SizeChanged += (_, _) => _vm.ActiveTab?.Host?.UpdateLayout();
        _vm.PopupPrompt = PromptPopupAsync;
        SetupSuggestions();
        AddressBox.LostFocus += (_, _) => SuggestList.Visibility = Visibility.Collapsed;
        AddAccelerators();
        _vm.RestoreOrStart();
        TabList.SelectedItem = _vm.ActiveTab;
    }


    private void AddAccelerators()
    {
        RootGrid.KeyboardAccelerators.Add(Accel(VirtualKey.T, VirtualKeyModifiers.Control, OnAccelNewTab));
        RootGrid.KeyboardAccelerators.Add(Accel(VirtualKey.W, VirtualKeyModifiers.Control, OnAccelCloseTab));
        RootGrid.KeyboardAccelerators.Add(Accel(VirtualKey.L, VirtualKeyModifiers.Control, OnAccelFocusAddress));
        RootGrid.KeyboardAccelerators.Add(Accel(VirtualKey.R, VirtualKeyModifiers.Control, OnAccelReload));
        RootGrid.KeyboardAccelerators.Add(Accel(VirtualKey.H, VirtualKeyModifiers.Control, OnAccelHistory));
        RootGrid.KeyboardAccelerators.Add(Accel(VirtualKey.B, VirtualKeyModifiers.Control | VirtualKeyModifiers.Shift, OnAccelBookmarks));
        RootGrid.KeyboardAccelerators.Add(Accel(VirtualKey.Left, VirtualKeyModifiers.Menu, OnAccelBack));
        RootGrid.KeyboardAccelerators.Add(Accel(VirtualKey.Right, VirtualKeyModifiers.Menu, OnAccelForward));
        RootGrid.KeyboardAccelerators.Add(Accel(VirtualKey.F11, VirtualKeyModifiers.None, OnAccelFullScreen));
        RootGrid.KeyboardAccelerators.Add(Accel(VirtualKey.N, VirtualKeyModifiers.Control, OnAccelToggleSidebar));
    }

    private static KeyboardAccelerator Accel(VirtualKey key, VirtualKeyModifiers mods,
        TypedEventHandler<KeyboardAccelerator, KeyboardAcceleratorInvokedEventArgs> invoked)
    {
        var a = new KeyboardAccelerator { Key = key, Modifiers = mods };
        a.Invoked += invoked;
        return a;
    }

    private async System.Threading.Tasks.Task<ContentDialogResult> ShowDialogAsync(ContentDialog dlg)
        => await dlg.ShowAsync();

    private async System.Threading.Tasks.Task<bool> PromptPopupAsync(string uri)
    {
        string host;
        try { host = new Uri(uri).Host; } catch { host = uri; }
        var dlg = new ContentDialog
        {
            Title = "Open popup?",
            Content = $"{host} wants to open a new window.",
            PrimaryButtonText = "Allow",
            SecondaryButtonText = "Block",
            XamlRoot = RootGrid.XamlRoot,
        };
        return await ShowDialogAsync(dlg) == ContentDialogResult.Primary;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(BrowserViewModel.ActiveTab))
        {
            if (TabList.SelectedItem != _vm.ActiveTab) TabList.SelectedItem = _vm.ActiveTab;
            BlankState.Visibility = _vm.ActiveTab is null ? Visibility.Visible : Visibility.Collapsed;
            _suppressSuggest = true;
            AddressBox.Text = _vm.Address;
            _suppressSuggest = false;
            _vm.ActiveTab?.Host?.UpdateLayout();
            EnsureHostKeys(_vm.ActiveTab?.Host);
        }
        else if (e.PropertyName == nameof(BrowserViewModel.Address))
        {
            if (AddressBox.FocusState != FocusState.Unfocused)
            {
                _suppressSuggest = true;
                AddressBox.Text = _vm.Address;
                _suppressSuggest = false;
            }
        }
    }

    private void OnNewTabClick(object sender, RoutedEventArgs e) => _vm.NewTab();

    private void OnCloseTabClick(object sender, RoutedEventArgs e)
    {
        if ((sender as Button)?.Tag is TabViewModel tab) _vm.CloseTab(tab);
    }

    private void OnMuteTabClick(object sender, RoutedEventArgs e)
    {
        if ((sender as Button)?.Tag is TabViewModel tab) ToggleMute(tab);
    }

    private void ToggleMute(TabViewModel tab)
    {
        if (tab.Host is null) return;
        tab.Host.ToggleMute();
        tab.IsMuted = tab.Host.IsMuted;
    }

    private void OnTabSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (TabList.SelectedItem is TabViewModel tab) _vm.ActiveTab = tab;
    }

    private void OnBackClick(object sender, RoutedEventArgs e) => _vm.Back();
    private void OnForwardClick(object sender, RoutedEventArgs e) => _vm.Forward();
    private void OnReloadClick(object sender, RoutedEventArgs e) => _vm.Reload();
    private void OnHomeClick(object sender, RoutedEventArgs e) => _vm.Home();

    private void OnAddressKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter)
        {
            e.Handled = true;
            SuggestList.Visibility = Visibility.Collapsed;
            _vm.Navigate(AddressBox.Text);
        }
    }

    private void OnAddressTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_suppressSuggest) return;
        _vm.UpdateSuggestions(AddressBox.Text);
        SuggestList.Visibility = _vm.Suggestions.Count > 0 && AddressBox.FocusState != FocusState.Unfocused
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void SetupSuggestions()
    {
        SuggestList.ItemTemplate = (DataTemplate)RootGrid.Resources["SuggestTemplate"];
    }

    private void OnRemoveSuggestionClick(object sender, RoutedEventArgs e)
    {
        if ((sender as Button)?.Tag is Suggestion s) _vm.RemoveSuggestion(s);
        SuggestList.Visibility = Visibility.Collapsed;
    }

    private void OnSuggestSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (SuggestList.SelectedItem is Suggestion s)
        {
            _suppressSuggest = true;
            AddressBox.Text = s.Url;
            _suppressSuggest = false;
            _vm.Navigate(s.Url);
        }
        SuggestList.Visibility = Visibility.Collapsed;
    }

    private void EnsureHostKeys(WebViewHost? host)
    {
        if (host is null) return;
        if (host.Control is null) { host.Created += (_, _) => EnsureHostKeys(host); return; }
        if (host.Control.KeyboardAccelerators.Count > 0) return;
        var c = host.Control;
        c.KeyboardAccelerators.Add(Accel(VirtualKey.T, VirtualKeyModifiers.Control, OnAccelNewTab));
        c.KeyboardAccelerators.Add(Accel(VirtualKey.W, VirtualKeyModifiers.Control, OnAccelCloseTab));
        c.KeyboardAccelerators.Add(Accel(VirtualKey.L, VirtualKeyModifiers.Control, OnAccelFocusAddress));
        c.KeyboardAccelerators.Add(Accel(VirtualKey.R, VirtualKeyModifiers.Control, OnAccelReload));
        c.KeyboardAccelerators.Add(Accel(VirtualKey.H, VirtualKeyModifiers.Control, OnAccelHistory));
        c.KeyboardAccelerators.Add(Accel(VirtualKey.N, VirtualKeyModifiers.Control, OnAccelToggleSidebar));
        c.KeyboardAccelerators.Add(Accel(VirtualKey.F11, VirtualKeyModifiers.None, OnAccelFullScreen));
    }

    private void OnAccelToggleSidebar(KeyboardAccelerator s, KeyboardAcceleratorInvokedEventArgs e)
    {
        e.Handled = true;
        _sidebarOpen = !_sidebarOpen;
        SidebarColumn.Width = _sidebarOpen ? new GridLength(280) : new GridLength(0);
        Sidebar.Visibility = _sidebarOpen ? Visibility.Visible : Visibility.Collapsed;
        _vm.ActiveTab?.Host?.UpdateLayout();
    }

    private bool _dragging;

    private const int IDC_ARROW = 32512;
    private const int IDC_SIZEWE = 32640;

    [DllImport("user32.dll")] private static extern IntPtr LoadCursor(IntPtr hInstance, int name);
    [DllImport("user32.dll")] private static extern IntPtr SetCursor(IntPtr hCursor);

    private void OnSplitterEntered(object sender, PointerRoutedEventArgs e)
        => SetCursor(LoadCursor(IntPtr.Zero, IDC_SIZEWE));

    private void OnSplitterExited(object sender, PointerRoutedEventArgs e)
        => SetCursor(LoadCursor(IntPtr.Zero, IDC_ARROW));

    private void OnSplitterPressed(object sender, PointerRoutedEventArgs e)
    {
        _dragging = true;
        SetCursor(LoadCursor(IntPtr.Zero, IDC_SIZEWE));
        Splitter.CapturePointer(e.Pointer);
    }

    private void OnSplitterMoved(object sender, PointerRoutedEventArgs e)
    {
        if (!_dragging) return;
        var x = e.GetCurrentPoint(RootGrid).Position.X;
        SidebarColumn.Width = new GridLength(Math.Clamp(x, 120, 480));
    }

    private void OnSplitterReleased(object sender, PointerRoutedEventArgs e)
    {
        _dragging = false;
        Splitter.ReleasePointerCapture(e.Pointer);
        SetCursor(LoadCursor(IntPtr.Zero, IDC_ARROW));
        _vm.ActiveTab?.Host?.UpdateLayout();
    }

    private void OnTabRightTapped(object sender, RightTappedRoutedEventArgs e)
    {
        if ((e.OriginalSource as DependencyObject)?.FindParent<ListViewItem>()?.Content is not TabViewModel tab) return;
        var menu = new MenuFlyout();
        var mute = new MenuFlyoutItem { Text = tab.Host?.IsMuted == true ? "Unmute" : "Mute" };
        mute.Click += (_, _) => ToggleMute(tab);
        var clearSite = new MenuFlyoutItem { Text = "Clear cached data" };
        clearSite.Click += (_, _) => _ = _vm.ClearSiteDataAsync(tab);
        var bm = new MenuFlyoutItem { Text = _bookmarks.Contains(tab.Url) ? "Remove bookmark" : "Bookmark" };
        bm.Click += (_, _) => _vm.ToggleBookmarkFor(tab);
        var nt = new MenuFlyoutItem { Text = "New tab" };
        nt.Click += (_, _) => _vm.NewTab();
        var close = new MenuFlyoutItem { Text = "Close" };
        close.Click += (_, _) => _vm.CloseTab(tab);
        menu.Items.Add(mute);
        menu.Items.Add(bm);
        menu.Items.Add(clearSite);
        menu.Items.Add(new MenuFlyoutSeparator());
        menu.Items.Add(nt);
        menu.Items.Add(close);
        menu.ShowAt(e.OriginalSource as FrameworkElement);
    }

    private void RebuildShortcuts()
    {
        ShortcutPanel.Children.Clear();
        var items = _vm.Shortcuts.ToList();
        for (var i = 0; i < items.Count; i += 5)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
            for (var j = i; j < Math.Min(i + 5, items.Count); j++)
            {
                var s = items[j];
                var btn = new Button { Width = 40, Height = 40, Padding = new Thickness(0), Tag = s };
                var letter = string.IsNullOrEmpty(s.Title) ? "•" : s.Title[..1].ToUpperInvariant();
                var fallback = new TextBlock { Text = letter, FontSize = 16, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                try
                {
                    var src = string.IsNullOrWhiteSpace(s.IconUrl)
                        ? $"https://www.google.com/s2/favicons?sz=64&domain={new Uri(s.Url).Host}"
                        : s.IconUrl;
                    var icon = new Image { Width = 22, Height = 22, Stretch = Stretch.Uniform, Source = new BitmapImage(new Uri(src)) };
                    icon.ImageFailed += (_, _) => btn.Content = fallback;
                    btn.Content = icon;
                }
                catch
                {
                    btn.Content = fallback;
                }
                btn.Click += (_, _) => _vm.NewTab(s.Url);
                row.Children.Add(btn);
            }
            ShortcutPanel.Children.Add(row);
        }
    }

    private void OnBookmarksClick(object sender, RoutedEventArgs e) => ShowBookmarksAsync();

    private async void ShowBookmarksAsync()
    {
        var list = new ListView
        {
            ItemTemplate = (DataTemplate)RootGrid.Resources["BookmarkTemplate"],
            ItemsSource = _bookmarks.Items,
            SelectionMode = ListViewSelectionMode.Single,
        };
        list.SelectionChanged += (_, _) =>
        {
            if (list.SelectedItem is Bookmark b) { _vm.Navigate(b.Url); (list.FindParent<ContentDialog>())?.Hide(); }
        };
        var dlg = new ContentDialog
        {
            Title = "Bookmarks",
            Content = list,
            PrimaryButtonText = "Close",
            XamlRoot = RootGrid.XamlRoot,
        };
        await ShowDialogAsync(dlg);
    }

    private async void ShowHistoryAsync()
    {
        var list = new ListView
        {
            ItemTemplate = (DataTemplate)RootGrid.Resources["HistoryTemplate"],
            ItemsSource = _history.Entries,
            SelectionMode = ListViewSelectionMode.Single,
        };
        list.SelectionChanged += (_, _) =>
        {
            if (list.SelectedItem is HistoryEntry h) { _vm.NewTab(h.Url); list.FindParent<ContentDialog>()?.Hide(); }
        };
        var dlg = new ContentDialog
        {
            Title = "History",
            Content = list,
            PrimaryButtonText = "Close",
            XamlRoot = RootGrid.XamlRoot,
        };
        await ShowDialogAsync(dlg);
    }

    private async void ShowDownloadsAsync()
    {
        var list = new ListView
        {
            ItemTemplate = (DataTemplate)RootGrid.Resources["DownloadsTemplate"],
            ItemsSource = _downloads.Items,
        };
        var dlg = new ContentDialog
        {
            Title = "Downloads",
            Content = list,
            PrimaryButtonText = "Close",
            XamlRoot = RootGrid.XamlRoot,
        };
        await ShowDialogAsync(dlg);
    }

    private void OnRemoveBookmarkClick(object sender, RoutedEventArgs e)
    {
        if ((sender as Button)?.Tag is Bookmark b) _bookmarks.Remove(b.Url);
    }

    private async void OnSettingsClick(object sender, RoutedEventArgs e)
    {
        var s = _settings.Settings;
        var panel = new StackPanel { Spacing = 10, Padding = new Thickness(4) };

        var theme = new ComboBox { SelectedIndex = s.Theme switch { "Light" => 0, "Dark" => 1, _ => 2 }, HorizontalAlignment = HorizontalAlignment.Stretch };
        theme.Items.Add("Light"); theme.Items.Add("Dark"); theme.Items.Add("System");
        panel.Children.Add(new TextBlock { Text = "Theme" });
        panel.Children.Add(theme);

        var home = new TextBox { Text = s.HomeUrl };
        panel.Children.Add(new TextBlock { Text = "Home page" });
        panel.Children.Add(home);


        var restore = new ToggleSwitch { IsOn = s.RestoreSession };
        panel.Children.Add(new TextBlock { Text = "Restore session on launch" });
        panel.Children.Add(restore);

        var adblock = new ToggleSwitch { IsOn = s.AdBlockEnabled };
        panel.Children.Add(new TextBlock { Text = "Block ads and trackers" });
        panel.Children.Add(adblock);

        var translate = new ToggleSwitch { IsOn = s.AutoTranslate };
        panel.Children.Add(new TextBlock { Text = "Auto-translate pages to English" });
        panel.Children.Add(translate);

        var font = new TextBox { Text = s.FontFamily };
        panel.Children.Add(new TextBlock { Text = "Font family" });
        panel.Children.Add(font);

        var fontSize = new Slider { Minimum = 8, Maximum = 24, StepFrequency = 1, Value = s.FontSize };
        panel.Children.Add(new TextBlock { Text = "Font size" });
        panel.Children.Add(fontSize);

        var radius = new Slider { Minimum = 0, Maximum = 20, StepFrequency = 1, Value = s.CornerRadius };
        panel.Children.Add(new TextBlock { Text = "Card corner radius" });
        panel.Children.Add(radius);

        var spaces = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch, ItemsSource = _vm.Spaces, DisplayMemberPath = nameof(Space.Name), SelectedItem = _vm.ActiveSpace };
        var spaceRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        spaceRow.Children.Add(spaces);
        var addSpace = new Button { Content = "+" };
        var delSpace = new Button { Content = "-" };
        spaceRow.Children.Add(addSpace);
        spaceRow.Children.Add(delSpace);
        addSpace.Click += (_, _) => { _vm.NewSpace(); spaces.ItemsSource = null; spaces.ItemsSource = _vm.Spaces; spaces.SelectedItem = _vm.ActiveSpace; };
        delSpace.Click += (_, _) => { if (spaces.SelectedItem is Space sp) _vm.RemoveSpace(sp); spaces.ItemsSource = null; spaces.ItemsSource = _vm.Spaces; spaces.SelectedItem = _vm.ActiveSpace; };
        panel.Children.Add(new TextBlock { Text = "Spaces" });
        panel.Children.Add(spaceRow);

        var scName = new TextBox { PlaceholderText = "Shortcut name", Width = 140 };
        var scUrl = new TextBox { PlaceholderText = "https://example.com", Width = 200 };
        var scIcon = new TextBox { PlaceholderText = "Icon URL or file (optional)", Width = 180 };
        var scBrowse = new Button { Content = "Icon..." };
        var scAdd = new Button { Content = "Add" };
        var scRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        scRow.Children.Add(scName); scRow.Children.Add(scUrl); scRow.Children.Add(scAdd);
        var scRow2 = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        scRow2.Children.Add(scIcon); scRow2.Children.Add(scBrowse);
        scBrowse.Click += async (_, _) =>
        {
            try
            {
                var picker = new FileOpenPicker { SuggestedStartLocation = PickerLocationId.DocumentsLibrary };
                picker.FileTypeFilter.Add(".png"); picker.FileTypeFilter.Add(".jpg"); picker.FileTypeFilter.Add(".jpeg"); picker.FileTypeFilter.Add(".ico"); picker.FileTypeFilter.Add(".gif");
                WinRT.Interop.InitializeWithWindow.Initialize(picker, Microsoft.UI.Win32Interop.GetWindowFromWindowId(this.AppWindow.Id));
                var picked = await picker.PickSingleFileAsync();
                if (picked is not null) scIcon.Text = picked.Path;
            }
            catch { }
        };
        var scList = new StackPanel { Spacing = 2 };
        panel.Children.Add(new TextBlock { Text = "Shortcuts" });
        panel.Children.Add(scRow);
        panel.Children.Add(scRow2);
        panel.Children.Add(scList);

        void RefreshShortcuts()
        {
            scList.Children.Clear();
            foreach (var sc in _settings.Settings.Shortcuts.ToList())
            {
                var row = new Grid { ColumnSpacing = 8 };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var label = new TextBlock { Text = $"{sc.Title} — {sc.Url}", TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
                var rm = new Button { Content = "Remove" };
                Grid.SetColumn(label, 0); Grid.SetColumn(rm, 1);
                row.Children.Add(label); row.Children.Add(rm);
                rm.Click += (_, _) => { _vm.RemoveShortcut(sc); RebuildShortcuts(); RefreshShortcuts(); };
                scList.Children.Add(row);
            }
        }
        scAdd.Click += (_, _) => { _vm.AddShortcut(scName.Text, scUrl.Text, scIcon.Text); scName.Text = ""; scUrl.Text = ""; scIcon.Text = ""; RebuildShortcuts(); RefreshShortcuts(); };
        RefreshShortcuts();

        var tools = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        var historyBtn = new Button { Content = "History" };
        var downloadsBtn = new Button { Content = "Downloads" };
        var debugBtn = new Button { Content = "Diagnostics" };
        var clearBtn = new Button { Content = "Clear data" };
        var importBtn = new Button { Content = "Import Opera GX" };
        tools.Children.Add(historyBtn); tools.Children.Add(downloadsBtn); tools.Children.Add(debugBtn); tools.Children.Add(clearBtn); tools.Children.Add(importBtn);
        panel.Children.Add(new TextBlock { Text = "Tools" });
        panel.Children.Add(tools);

        var dlg = new ContentDialog
        {
            Title = "Settings",
            Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled },
            PrimaryButtonText = "Save",
            SecondaryButtonText = "Cancel",
            XamlRoot = RootGrid.XamlRoot,
        };
        historyBtn.Click += (_, _) => { dlg.Hide(); ShowHistoryAsync(); };
        downloadsBtn.Click += (_, _) => { dlg.Hide(); ShowDownloadsAsync(); };
        debugBtn.Click += (_, _) => { dlg.Hide(); OnStatsClick(this, new RoutedEventArgs()); };
        clearBtn.Click += async (_, _) => { await _vm.ClearBrowsingDataAsync(); dlg.Hide(); };
        importBtn.Click += async (_, _) => { await ImportOperaAsync(); };

        if (await ShowDialogAsync(dlg) == ContentDialogResult.Primary)
        {
            var themeName = theme.SelectedIndex switch { 0 => "Light", 1 => "Dark", _ => "System" };
            _settings.Update(With(_settings.Settings, theme: themeName, home: home.Text, restore: restore.IsOn, adblock: adblock.IsOn,
                translate: translate.IsOn, font: font.Text, fontSize: fontSize.Value, radius: (int)radius.Value));
            _vm.SetAdBlock(adblock.IsOn);
            ApplyTheme();
            RebuildShortcuts();
        }
    }

    private static Settings With(Settings s, string? theme = null, string? home = null, bool? restore = null,
        bool? adblock = null, bool? translate = null, string? font = null, double? fontSize = null,
        int? radius = null, List<Shortcut>? shortcuts = null) => new()
    {
        Theme = theme ?? s.Theme,
        SearchEngine = s.SearchEngine,
        HomeUrl = home ?? s.HomeUrl,
        RestoreSession = restore ?? s.RestoreSession,
        AdBlockEnabled = adblock ?? s.AdBlockEnabled,
        AutoTranslate = translate ?? s.AutoTranslate,
        FontFamily = font ?? s.FontFamily,
        FontSize = fontSize ?? s.FontSize,
        CornerRadius = radius ?? s.CornerRadius,
        Shortcuts = shortcuts ?? s.Shortcuts,
    };

    private void OnAccelNewTab(KeyboardAccelerator s, KeyboardAcceleratorInvokedEventArgs e) { e.Handled = true; _vm.NewTab(); }
    private void OnAccelCloseTab(KeyboardAccelerator s, KeyboardAcceleratorInvokedEventArgs e) { e.Handled = true; if (_vm.ActiveTab is { } t) _vm.CloseTab(t); }
    private void OnAccelFocusAddress(KeyboardAccelerator s, KeyboardAcceleratorInvokedEventArgs e) { e.Handled = true; AddressBox.Focus(FocusState.Programmatic); }
    private void OnAccelReload(KeyboardAccelerator s, KeyboardAcceleratorInvokedEventArgs e) { e.Handled = true; _vm.Reload(); }
    private void OnAccelHistory(KeyboardAccelerator s, KeyboardAcceleratorInvokedEventArgs e) { e.Handled = true; ShowHistoryAsync(); }
    private void OnAccelBookmarks(KeyboardAccelerator s, KeyboardAcceleratorInvokedEventArgs e) { e.Handled = true; ShowBookmarksAsync(); }
    private void OnAccelBack(KeyboardAccelerator s, KeyboardAcceleratorInvokedEventArgs e) { e.Handled = true; _vm.Back(); }
    private void OnAccelForward(KeyboardAccelerator s, KeyboardAcceleratorInvokedEventArgs e) { e.Handled = true; _vm.Forward(); }

    private void OnAccelFullScreen(KeyboardAccelerator s, KeyboardAcceleratorInvokedEventArgs e)
    {
        e.Handled = true;
        var appWindow = this.AppWindow;
        _fullScreen = !_fullScreen;
        appWindow.SetPresenter(_fullScreen ? AppWindowPresenterKind.FullScreen : AppWindowPresenterKind.Overlapped);
    }

    private async void OnStatsClick(object sender, RoutedEventArgs e)
    {
        try
        {
            var env = await EnvironmentProvider.GetAsync();
            var text = await ProcessProbe.ReportAsync(env);
            var box = new TextBox { Text = text, IsReadOnly = true, TextWrapping = TextWrapping.Wrap, FontFamily = new FontFamily("Consolas") };
            var openLog = new Button { Content = "Open debug log" };
            openLog.Click += (_, _) =>
            {
                try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Log.Path) { UseShellExecute = true }); } catch { }
            };
            var panel = new StackPanel { Spacing = 8 };
            panel.Children.Add(box);
            panel.Children.Add(openLog);
            var dlg = new ContentDialog { Title = $"Diagnostics (log: {Log.Path})", Content = panel, PrimaryButtonText = "Close", XamlRoot = RootGrid.XamlRoot };
            await ShowDialogAsync(dlg);
        }
        catch (Exception ex)
        {
            var dlg = new ContentDialog { Title = "Diagnostics", Content = ex.Message, PrimaryButtonText = "Close", XamlRoot = RootGrid.XamlRoot };
            await ShowDialogAsync(dlg);
        }
    }

    private async System.Threading.Tasks.Task ImportOperaAsync()
    {
        try
        {
            var picker = new FileOpenPicker { SuggestedStartLocation = PickerLocationId.DocumentsLibrary };
            picker.FileTypeFilter.Add(".json");
            WinRT.Interop.InitializeWithWindow.Initialize(picker, Microsoft.UI.Win32Interop.GetWindowFromWindowId(this.AppWindow.Id));
            var file = await picker.PickSingleFileAsync();
            if (file is null) return;
            var json = await File.ReadAllTextAsync(file.Path);
            using var doc = JsonDocument.Parse(json);
            var count = 0;
            void Walk(JsonElement e)
            {
                if (e.ValueKind != JsonValueKind.Object) return;
                if (e.TryGetProperty("type", out var t) && t.GetString() == "url" &&
                    e.TryGetProperty("url", out var u) && u.GetString() is { Length: > 0 } url)
                {
                    var name = e.TryGetProperty("name", out var n) ? n.GetString() : null;
                    if (_bookmarks.Add(url, name ?? url)) count++;
                }
                if (e.TryGetProperty("children", out var ch) && ch.ValueKind == JsonValueKind.Array)
                    foreach (var c in ch.EnumerateArray()) Walk(c);
                if (e.TryGetProperty("roots", out var roots))
                    foreach (var r in roots.EnumerateObject()) Walk(r.Value);
            }
            Walk(doc.RootElement);
            Log.Write($"Opera import: {count} bookmarks");
        }
        catch (Exception ex) { Log.Write("Opera import failed: " + ex.Message); }
    }

    private void ApplyTheme()
    {
        var theme = _settings.Settings.Theme switch
        {
            "Light" => ElementTheme.Light,
            "Dark" => ElementTheme.Dark,
            _ => ElementTheme.Default,
        };
        RootGrid.RequestedTheme = theme;
        var dark = theme == ElementTheme.Dark ||
                   (theme == ElementTheme.Default && Application.Current.RequestedTheme == ApplicationTheme.Dark);
        var t = dark ? ElementTheme.Dark : ElementTheme.Light;

        RootGrid.Background = new SolidColorBrush(Colors.Transparent);
        Sidebar.Background = Application.Current.Resources["GlassBrush"] as Brush;
        AddressBox.Background = new SolidColorBrush(Colors.Transparent);
        AddressBox.Foreground = Application.Current.Resources["InkBrush"] as Brush;
        AddressBox.BorderBrush = Application.Current.Resources["HairlineBrush"] as Brush;

        var radius = new CornerRadius(_settings.Settings.CornerRadius);
        AddressBox.CornerRadius = radius;

        try
        {
            var font = new FontFamily(_settings.Settings.FontFamily);
            var size = _settings.Settings.FontSize;
            AddressBox.FontFamily = font;
            AddressBox.FontSize = size;
            TabList.FontFamily = font;
            TabList.FontSize = size;
            ApplyFont(Sidebar, font, size);
        }
        catch { }
    }

    private static void ApplyFont(DependencyObject root, FontFamily font, double size)
    {
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is Control c)
            {
                if (c.FontFamily?.Source != "Segoe MDL2 Assets") { c.FontFamily = font; c.FontSize = size; }
            }
            else if (child is TextBlock t)
            {
                if (t.FontFamily?.Source != "Segoe MDL2 Assets") { t.FontFamily = font; t.FontSize = size; }
            }
            ApplyFont(child, font, size);
        }
    }
}

static class VisualTreeExtensions
{
    public static T? FindParent<T>(this DependencyObject child) where T : DependencyObject
    {
        var parent = VisualTreeHelper.GetParent(child);
        while (parent is not null)
        {
            if (parent is T t) return t;
            parent = VisualTreeHelper.GetParent(parent);
        }
        return null;
    }
}