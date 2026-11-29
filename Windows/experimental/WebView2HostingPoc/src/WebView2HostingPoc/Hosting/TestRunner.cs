using System;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.Web.WebView2.Core;
using WinRT.Interop;

namespace WebView2HostingPoc.Hosting;

/// <summary>
/// The required PoC tests. Each returns (pass, detail) and logs through the
/// supplied callback. Controllers created here are disposed before returning.
/// </summary>
public sealed class TestRunner
{
    private readonly Window _window;
    private readonly Func<string, Task> _log;

    public TestRunner(Window window, Func<string, Task> log)
    {
        _window = window;
        _log = log;
    }

    private async Task<CoreWebView2Controller> NewControllerAsync(string profile, bool inPrivate)
    {
        var env = await EnvironmentProvider.GetAsync();
        var hwnd = WindowNative.GetWindowHandle(_window);
        var opts = EnvironmentProvider.CreateOptions(profile, inPrivate);
        var c = await env.CreateCoreWebView2ControllerAsync(hwnd, opts);
        c.Bounds = new System.Drawing.Rectangle(0, 0, 400, 300);
        return c;
    }

    private static async Task SetCookieAsync(CoreWebView2 core, string name, string value)
    {
        var cm = core.Profile.CookieManager;
        var cookie = cm.CreateCookie(name, value, ".example.com", "/");
        cm.AddOrUpdateCookie(cookie);
        await Task.CompletedTask;
    }

    private static async Task<bool> HasCookieAsync(CoreWebView2 core, string name)
    {
        var cookies = await core.Profile.CookieManager.GetCookiesAsync("https://example.com/");
        foreach (var c in cookies)
            if (c.Name == name) return true;
        return false;
    }

    /// <summary>Two regular profiles must not share cookies.</summary>
    public async Task<(bool pass, string detail)> CookieIsolationAsync()
    {
        using var a = await NewControllerAsync("poc-a", inPrivate: false);
        using var b = await NewControllerAsync("poc-b", inPrivate: false);
        await SetCookieAsync(a.CoreWebView2, "sid", "A-secret");
        var aHas = await HasCookieAsync(a.CoreWebView2, "sid");
        var bHas = await HasCookieAsync(b.CoreWebView2, "sid");
        var pass = aHas && !bHas;
        return (pass, $"profile poc-a has sid={aHas}; poc-b has sid={bHas} (expect True/False)");
    }

    /// <summary>Two controllers reusing one profile name must share cookies.</summary>
    public async Task<(bool pass, string detail)> SameNameShareAsync()
    {
        using var a = await NewControllerAsync("poc-share", inPrivate: false);
        using var b = await NewControllerAsync("poc-share", inPrivate: false);
        await SetCookieAsync(a.CoreWebView2, "sid", "shared");
        var bHas = await HasCookieAsync(b.CoreWebView2, "sid");
        return (bHas, $"second controller on same profile sees sid={bHas} (expect True)");
    }

    /// <summary>Two private profiles (unique names) must be isolated; same name shares.</summary>
    public async Task<(bool pass, string detail)> PrivateIsolationAsync()
    {
        using var a = await NewControllerAsync("priv-guid-1", inPrivate: true);
        using var b = await NewControllerAsync("priv-guid-2", inPrivate: true);
        await SetCookieAsync(a.CoreWebView2, "sid", "private-A");
        var aHas = await HasCookieAsync(a.CoreWebView2, "sid");
        var bHas = await HasCookieAsync(b.CoreWebView2, "sid");

        using var c = await NewControllerAsync("priv-guid-3", inPrivate: true);
        using var d = await NewControllerAsync("priv-guid-3", inPrivate: true);
        await SetCookieAsync(c.CoreWebView2, "sid2", "shared-private");
        var dHas = await HasCookieAsync(d.CoreWebView2, "sid2");

        var isolated = aHas && !bHas;
        var sameNameShares = dHas;
        var pass = isolated && sameNameShares && a.CoreWebView2.Profile.IsInPrivateModeEnabled && b.CoreWebView2.Profile.IsInPrivateModeEnabled;
        return (pass, $"unique-name private isolated={isolated} (a={aHas},b={bHas}); same-name private shares={sameNameShares}; both InPrivate=True");
    }

    /// <summary>Suspend, resume, dispose, recreate on the live UI host.</summary>
    public async Task<(bool pass, string detail)> SuspendResumeDisposeRecreateAsync(IHostProbe host)
    {
        var core = await host.CreateAsync("poc-lifecycle", inPrivate: false);
        await core.NavigateToStringAsync("<h1 style='font:20px sans-serif'>lifecycle</h1>");

        var suspended = await host.TrySuspendAsync();
        host.Resume();
        var isSuspendedAfterResume = core.IsSuspended;

        await host.DisposeAsync();
        var recreated = await host.CreateAsync("poc-lifecycle", inPrivate: false);
        var recreatedOk = recreated is not null;

        var pass = suspended && !isSuspendedAfterResume && recreatedOk;
        return (pass, $"TrySuspend returned={suspended}; IsSuspended after resume={isSuspendedAfterResume}; recreated={recreatedOk}");
    }
}