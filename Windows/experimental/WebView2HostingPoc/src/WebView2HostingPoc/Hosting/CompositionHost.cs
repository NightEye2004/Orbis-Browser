using System;
using System.Drawing;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.Web.WebView2.Core;
using WinRT.Interop;
using Windows.Foundation;

namespace WebView2HostingPoc.Hosting;

/// <summary>
/// Visual hosting: a <see cref="CoreWebView2CompositionController"/> whose visual
/// tree is connected to a XAML element's composition visual.
///
/// PoC limitation (documented, not assumed): input is NOT forwarded here. Visual
/// hosting requires the app to call SendMouseInput/SendPointerInput and to
/// implement accessibility itself. This probe proves creation, profile selection,
/// bounds, and rendering only.
/// </summary>
public sealed class CompositionHost : IHostProbe
{
    private readonly Window _window;
    private readonly FrameworkElement _placeholder;
    private CoreWebView2CompositionController? _controller;
    private CoreWebView2? _core;
    private EventHandler? _scaleHandler;

    public CompositionHost(Window window, FrameworkElement placeholder)
    {
        _window = window;
        _placeholder = placeholder;
    }

    public string Strategy => "Composition CoreWebView2CompositionController";

    public double RasterizationScale => _controller?.RasterizationScale ?? 1.0;

    public event EventHandler? RasterizationScaleChanged;

    public async Task<CoreWebView2> CreateAsync(string profileName, bool inPrivate)
    {
        var env = await EnvironmentProvider.GetAsync();
        var hwnd = WindowNative.GetWindowHandle(_window);
        var options = EnvironmentProvider.CreateOptions(profileName, inPrivate);

        _controller = await env.CreateCoreWebView2CompositionControllerAsync(hwnd, options);
        _controller.ShouldDetectMonitorScaleChanges = true;
        _scaleHandler = (_, _) => RasterizationScaleChanged?.Invoke(this, EventArgs.Empty);
        _controller.RasterizationScaleChanged += _scaleHandler;

        // Connect the WebView visual tree to the placeholder's composition visual.
        var visual = ElementCompositionPreview.GetElementVisual(_placeholder);
        _controller.RootVisualTarget = visual;

        _core = _controller.CoreWebView2;
        UpdateLayout();
        return _core;
    }

    public void UpdateLayout()
    {
        if (_controller is null) return;
        var scale = GetScale();
        var t = _placeholder.TransformToVisual(null);
        var p = t.TransformPoint(new Point(0, 0));
        _controller.Bounds = new Rectangle(
            (int)Math.Round(p.X * scale),
            (int)Math.Round(p.Y * scale),
            (int)Math.Round(_placeholder.ActualWidth * scale),
            (int)Math.Round(_placeholder.ActualHeight * scale));
    }

    public void MoveFocus(CoreWebView2MoveFocusReason reason) => _controller?.MoveFocus(reason);

    public void SetVisible(bool visible)
    {
        if (_controller is not null) _controller.IsVisible = visible;
    }

    public async Task<bool> TrySuspendAsync()
    {
        if (_core is null) return false;
        SetVisible(false);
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
        var dpi = NativeMethods.GetDpiForWindow(WindowNative.GetWindowHandle(_window));
        return dpi == 0 ? 1.0 : dpi / 96.0;
    }

    public ValueTask DisposeAsync()
    {
        if (_controller is not null)
        {
            if (_scaleHandler is not null) _controller.RasterizationScaleChanged -= _scaleHandler;
            _controller.RootVisualTarget = null;
            _controller.Dispose();
            _controller = null;
        }
        _core = null;
        return ValueTask.CompletedTask;
    }
}