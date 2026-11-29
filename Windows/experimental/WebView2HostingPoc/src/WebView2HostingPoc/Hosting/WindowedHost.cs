using System;
using System.Drawing;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.Web.WebView2.Core;
using WinRT.Interop;

namespace WebView2HostingPoc.Hosting;

/// <summary>
/// Windowed hosting: a manual <see cref="CoreWebView2Controller"/> parented to the
/// top-level window HWND. The OS routes input directly; focus/tabbing and
/// accessibility are provided by windowed hosting. Positioned via Bounds.
/// </summary>
public sealed class WindowedHost : IHostProbe
{
    private readonly Window _window;
    private readonly FrameworkElement _placeholder;
    private CoreWebView2Controller? _controller;
    private CoreWebView2? _core;
    private EventHandler? _scaleHandler;

    public WindowedHost(Window window, FrameworkElement placeholder)
    {
        _window = window;
        _placeholder = placeholder;
    }

    public string Strategy => "Windowed CoreWebView2Controller";

    public double RasterizationScale => _controller?.RasterizationScale ?? 1.0;

    public event EventHandler? RasterizationScaleChanged;

    public async Task<CoreWebView2> CreateAsync(string profileName, bool inPrivate)
    {
        var env = await EnvironmentProvider.GetAsync();
        var hwnd = WindowNative.GetWindowHandle(_window);
        var options = EnvironmentProvider.CreateOptions(profileName, inPrivate);

        _controller = await env.CreateCoreWebView2ControllerAsync(hwnd, options);
        _controller.ShouldDetectMonitorScaleChanges = true;
        _scaleHandler = (_, _) => RasterizationScaleChanged?.Invoke(this, EventArgs.Empty);
        _controller.RasterizationScaleChanged += _scaleHandler;

        _core = _controller.CoreWebView2;
        UpdateLayout();
        return _core;
    }

    public void UpdateLayout()
    {
        if (_controller is null) return;
        var scale = GetScale();
        var t = _placeholder.TransformToVisual(null);
        var p = t.TransformPoint(new Windows.Foundation.Point(0, 0));
        var x = (int)Math.Round(p.X * scale);
        var y = (int)Math.Round(p.Y * scale);
        var w = (int)Math.Round(_placeholder.ActualWidth * scale);
        var h = (int)Math.Round(_placeholder.ActualHeight * scale);
        _controller.Bounds = new Rectangle(x, y, w, h);
    }

    public void MoveFocus(CoreWebView2MoveFocusReason reason) => _controller?.MoveFocus(reason);

    public void SetVisible(bool visible)
    {
        if (_controller is not null) _controller.IsVisible = visible;
    }

    public async Task<bool> TrySuspendAsync()
    {
        if (_core is null) return false;
        SetVisible(false); // TrySuspend requires IsVisible == false
        return await _core.TrySuspendAsync();
    }

    public void Resume()
    {
        _core?.Resume();
        SetVisible(true);
    }

    private double GetScale()
    {
        if (_controller is { RasterizationScale: > 0 } c) return c.RasterizationScale;
        var hwnd = WindowNative.GetWindowHandle(_window);
        var dpi = NativeMethods.GetDpiForWindow(hwnd);
        return dpi == 0 ? 1.0 : dpi / 96.0;
    }

    public ValueTask DisposeAsync()
    {
        if (_controller is not null)
        {
            if (_scaleHandler is not null) _controller.RasterizationScaleChanged -= _scaleHandler;
            _controller.Dispose();
            _controller = null;
        }
        _core = null;
        return ValueTask.CompletedTask;
    }
}