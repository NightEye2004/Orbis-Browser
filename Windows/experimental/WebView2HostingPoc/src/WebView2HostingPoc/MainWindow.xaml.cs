using System;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WebView2HostingPoc.Hosting;
using WinRT.Interop;

namespace WebView2HostingPoc;

public sealed partial class MainWindow : Window
{
    private IHostProbe? _host;
    private TestRunner? _tests;
    private bool _loaded;

    public MainWindow()
    {
        this.InitializeComponent();
    }

    private async void OnRootLoaded(object sender, RoutedEventArgs e)
    {
        if (_loaded) return;
        _loaded = true;
        _tests = new TestRunner(this, LogAsync);
        WebViewPlaceholder.SizeChanged += (_, _) => _host?.UpdateLayout();
        RootGrid.LayoutUpdated += (_, _) => _host?.UpdateLayout();
        await LogAsync($"OS: {Environment.OSVersion.Version}  |  UDF: {EnvironmentProvider.UserDataFolder}");
    }

    private async Task LogAsync(string message)
    {
        await DispatcherQueue.EnqueueAsync(() =>
        {
            LogBox.Text += $"[{DateTime.Now:HH:mm:ss}] {message}\n";
            StatusText.Text = message.Length > 80 ? message[..80] + "…" : message;
        });
    }

    private async Task<IHostProbe> CreateHostAsync(string profile = "poc-default", bool inPrivate = false)
    {
        if (_host is not null) await _host.DisposeAsync();
        _host = HostCombo.SelectedIndex switch
        {
            1 => new CompositionHost(this, WebViewPlaceholder),
            2 => new XamlHost(this, WebViewPlaceholder),
            _ => new WindowedHost(this, WebViewPlaceholder),
        };
        var core = await _host.CreateAsync(profile, inPrivate);
        _host.RasterizationScaleChanged += (_, _) => _ = OnDpiReport();
        await core.NavigateToStringAsync(
            "<html><body style='font:16px sans-serif;padding:12px'><h1>PoC</h1>" +
            $"<p>host: <b>{_host.Strategy}</b><br>profile: <b>{profile}</b> inPrivate={inPrivate}</p>" +
            "<p>Try Tab to move focus out; resize the window; drag to another monitor.</p></body></html>");
        await LogAsync($"Created host: {_host.Strategy} (profile={profile}, inPrivate={inPrivate})");
        return _host;
    }

    private async void OnCreateHost(object sender, RoutedEventArgs e)
    {
        try { await CreateHostAsync(); }
        catch (Exception ex) { await LogAsync("Create host FAILED: " + ex.Message); }
    }

    private async void OnDisposeHost(object sender, RoutedEventArgs e)
    {
        if (_host is null) { await LogAsync("No host."); return; }
        await _host.DisposeAsync();
        _host = null;
        await LogAsync("Host disposed.");
    }

    private async void OnRunAllTests(object sender, RoutedEventArgs e)
    {
        if (_tests is null) return;
        await LogAsync("=== Run all tests ===");
        await RunAndLog("Cookie isolation", _tests.CookieIsolationAsync);
        await RunAndLog("Same-name share", _tests.SameNameShareAsync);
        await RunAndLog("Private isolation", _tests.PrivateIsolationAsync);
        await RunAndLog("Suspend/Resume/Dispose/Recreate", () => _tests!.SuspendResumeDisposeRecreateAsync(_host ??= new WindowedHost(this, WebViewPlaceholder)));
        await OnProcessInfo(sender, e);
        await LogAsync("=== done ===");
    }

    private async Task RunAndLog(string name, Func<Task<(bool pass, string detail)>> test)
    {
        try
        {
            var (pass, detail) = await test();
            await LogAsync($"{(pass ? "PASS" : "FAIL")}  {name}: {detail}");
        }
        catch (Exception ex)
        {
            await LogAsync($"ERROR {name}: {ex.GetType().Name}: {ex.Message}");
        }
    }

    private async void OnCookieIsolation(object sender, RoutedEventArgs e)
    {
        if (_tests is null) return;
        await RunAndLog("Cookie isolation", _tests.CookieIsolationAsync);
    }

    private async void OnSameNameShare(object sender, RoutedEventArgs e)
    {
        if (_tests is null) return;
        await RunAndLog("Same-name share", _tests.SameNameShareAsync);
    }

    private async void OnPrivateIsolation(object sender, RoutedEventArgs e)
    {
        if (_tests is null) return;
        await RunAndLog("Private isolation", _tests.PrivateIsolationAsync);
    }

    private async void OnSuspendResume(object sender, RoutedEventArgs e)
    {
        if (_host is null) { await LogAsync("Create a host first."); return; }
        var suspended = await _host.TrySuspendAsync();
        await LogAsync($"TrySuspendAsync -> {suspended}");
        _host.Resume();
        await LogAsync("Resumed.");
    }

    private async void OnDisposeRecreate(object sender, RoutedEventArgs e)
    {
        if (_tests is null) return;
        await RunAndLog("Dispose/Recreate", () => _tests!.SuspendResumeDisposeRecreateAsync(_host ??= new WindowedHost(this, WebViewPlaceholder)));
    }

    private async void OnFocusKeyboard(object sender, RoutedEventArgs e)
    {
        if (_host is null) { await LogAsync("Create a host first."); return; }
        _host.MoveFocus(Microsoft.Web.WebView2.Core.CoreWebView2MoveFocusReason.Programmatic);
        await LogAsync("MoveFocus(Programmatic) sent. Press Tab repeatedly: focus should enter the page and Tab out should raise MoveFocusRequested (manual check).");
    }

    private async void OnResize(object sender, RoutedEventArgs e)
    {
        if (_host is null) { await LogAsync("Create a host first."); return; }
        WebViewPlaceholder.Width = WebViewPlaceholder.Width > 500 ? 320 : 760;
        _host.UpdateLayout();
        await LogAsync($"Resized placeholder -> {WebViewPlaceholder.ActualWidth}x{WebViewPlaceholder.ActualHeight}; bounds updated.");
    }

    private async void OnDpiReport(object sender, RoutedEventArgs e)
    {
        var scale = _host?.RasterizationScale ?? 0;
        var dpi = NativeMethods.GetDpiForWindow(WindowNative.GetWindowHandle(this));
        await LogAsync($"RasterizationScale={scale:F2}  GetDpiForWindow={dpi}  ({dpi / 96.0:F2}x). Move window to another monitor to observe change.");
    }

    private async void OnProcessInfo(object sender, RoutedEventArgs e)
    {
        try
        {
            var env = await EnvironmentProvider.GetAsync();
            var procs = await ProcessProbe.CollectAsync(env);
            await LogAsync(ProcessProbe.Format(procs));
        }
        catch (Exception ex)
        {
            await LogAsync("Process info failed: " + ex.Message);
        }
    }

    private async void OnClearLog(object sender, RoutedEventArgs e)
    {
        LogBox.Text = string.Empty;
        await LogAsync("Log cleared.");
    }

    private async void OnOpenDataDir(object sender, RoutedEventArgs e)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(EnvironmentProvider.UserDataFolder) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            await LogAsync("Open data dir failed: " + ex.Message);
        }
    }
}