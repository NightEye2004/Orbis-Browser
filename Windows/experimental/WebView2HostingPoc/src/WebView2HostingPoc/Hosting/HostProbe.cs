using System;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;

namespace WebView2HostingPoc.Hosting;

/// <summary>
/// Common surface the PoC exercises for every hosting strategy. Implementations
/// must not assume a capability works until the probe proves it (see README).
/// </summary>
public interface IHostProbe : IAsyncDisposable
{
    string Strategy { get; }

    /// <summary>Create the controller for a profile and make <see cref="CoreWebView2"/> available.</summary>
    Task<CoreWebView2> CreateAsync(string profileName, bool inPrivate);

    /// <summary>Recompute bounds/layout after a resize or move. No-op if not applicable.</summary>
    void UpdateLayout();

    /// <summary>Move focus into the WebView (keyboard). Returns the focus reason used.</summary>
    void MoveFocus(CoreWebView2MoveFocusReason reason);

    /// <summary>Set visibility (also the precondition for TrySuspendAsync).</summary>
    void SetVisible(bool visible);

    /// <summary>Try to suspend; returns false if blocked (audio/capture/etc.).</summary>
    Task<bool> TrySuspendAsync();

    /// <summary>Resume a suspended WebView.</summary>
    void Resume();

    /// <summary>Current rasterization scale (DPI + text scale).</summary>
    double RasterizationScale { get; }

    /// <summary>Raised when RasterizationScale changes (DPI/monitor/text-scale).</summary>
    event EventHandler? RasterizationScaleChanged;
}