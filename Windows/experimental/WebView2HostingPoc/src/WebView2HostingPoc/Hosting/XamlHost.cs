using System;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;

namespace WebView2HostingPoc.Hosting;

/// <summary>
/// WinUI 3 XAML <see cref="WebView2"/> control probe.
///
/// Verified limitation (see README): the XAML control creates the DEFAULT profile
/// only. It exposes no CoreWebView2ControllerOptions / ProfileName /
/// IsInPrivateModeEnabled, so it cannot express multi-profile or private tabs.
/// This probe exists to prove that limitation, not to be used for tabs.
/// </summary>
public sealed class XamlHost : IHostProbe
{
    private readonly FrameworkElement _placeholder;
    private Microsoft.UI.Xaml.Controls.WebView2? _control;

    public XamlHost(Window window, FrameworkElement placeholder)
    {
        _placeholder = placeholder;
    }

    public string Strategy => "XAML WebView2 (default profile only)";

    // The XAML control does not expose a controller, so scale is not observable here.
    public double RasterizationScale => 1.0;

    public event EventHandler? RasterizationScaleChanged;

    public async Task<CoreWebView2> CreateAsync(string profileName, bool inPrivate)
    {
        if (!string.IsNullOrEmpty(profileName) || inPrivate)
        {
            throw new NotSupportedException(
                "XAML WebView2 cannot select a profile or enable InPrivate. " +
                "This proves the control is default-profile-only; use a manual controller for tabs.");
        }

        var env = await EnvironmentProvider.GetAsync();
        _control = new Microsoft.UI.Xaml.Controls.WebView2();
        _placeholder.Children.Add(_control);
        await _control.EnsureCoreWebView2Async(env);
        return _control.CoreWebView2;
    }

    public void UpdateLayout() { /* XAML layout is automatic. */ }

    public void MoveFocus(CoreWebView2MoveFocusReason reason)
    {
        // The control manages focus itself; emulate a programmatic move.
        _control?.Focus(FocusState.Programmatic);
    }

    public void SetVisible(bool visible) { if (_control is not null) _control.Visibility = visible ? Visibility.Visible : Visibility.Collapsed; }

    public async Task<bool> TrySuspendAsync()
    {
        if (_control?.CoreWebView2 is not { } core) return false;
        SetVisible(false);
        return await core.TrySuspendAsync();
    }

    public void Resume()
    {
        _control?.CoreWebView2?.Resume();
        SetVisible(true);
    }

    public ValueTask DisposeAsync()
    {
        if (_control is not null)
        {
            _placeholder.Children.Remove(_control);
            _control = null;
        }
        return ValueTask.CompletedTask;
    }
}