using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;
using Windows.Storage.Streams;

namespace Orbis.Windows.Services;

/// <summary>
/// Basic ad/tracker blocking: a host-suffix blocklist enforced via
/// WebResourceRequested (WebView2 has no declarative content-blocker). The
/// handler is allocation-light: parse host once, hash-set lookup, block.
/// </summary>
public sealed class AdBlockService
{
    private readonly HashSet<string> _domains = new(StringComparer.OrdinalIgnoreCase);
    private readonly string _userList = JsonStore.AppData("blocklist.txt");
    private bool _enabled = true;

    public int Count => _domains.Count;
    public bool Enabled => _enabled;

    public AdBlockService()
    {
        LoadSeed();
        LoadUserList();
    }

    public void SetEnabled(bool enabled) => _enabled = enabled;

    private void LoadSeed()
    {
        foreach (var d in Seed) _domains.Add(d);
    }

    private void LoadUserList()
    {
        try
        {
            if (!File.Exists(_userList)) return;
            foreach (var line in File.ReadLines(_userList))
            {
                var t = line.Trim();
                if (t.Length == 0 || t.StartsWith('#')) continue;
                if (t.StartsWith("||")) t = t[2..];
                var caret = t.IndexOf('^');
                if (caret >= 0) t = t[..caret];
                t = t.Trim('.');
                if (t.Length > 0 && t.Contains('.')) _domains.Add(t);
            }
        }
        catch { /* ignore malformed user list */ }
    }

    public bool IsBlocked(string url)
    {
        if (!_enabled) return false;
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return false;
        var host = uri.Host;
        if (host.Length == 0) return false;
        if (_domains.Contains(host)) return true;
        var dot = host.IndexOf('.');
        return dot > 0 && _domains.Contains(host[(dot + 1)..]);
    }

    /// <summary>Attach blocking to one CoreWebView2 (call per tab).</summary>
    public void Attach(CoreWebView2 core, CoreWebView2Environment env)
    {
        // Per-domain filters keep WebResourceRequested off the hot path for every
        // request (a "*" filter made page loads like YouTube very slow).
        foreach (var d in _domains)
        {
            core.AddWebResourceRequestedFilter("*." + d, CoreWebView2WebResourceContext.All, CoreWebView2WebResourceRequestSourceKinds.All);
            core.AddWebResourceRequestedFilter("http://" + d + "/*", CoreWebView2WebResourceContext.All, CoreWebView2WebResourceRequestSourceKinds.All);
            core.AddWebResourceRequestedFilter("https://" + d + "/*", CoreWebView2WebResourceContext.All, CoreWebView2WebResourceRequestSourceKinds.All);
        }
        core.WebResourceRequested += (_, e) =>
        {
            if (!_enabled || !IsBlocked(e.Request.Uri)) return;
            try
            {
                using var stream = new InMemoryRandomAccessStream();
                e.Response = env.CreateWebResourceResponse(stream, 403, "Blocked", "text/plain");
            }
            catch { /* if blocking fails, let the request through */ }
        };
    }

    private static readonly string[] Seed =
    {
        "doubleclick.net", "googlesyndication.com", "google-analytics.com", "googletagmanager.com",
        "adservice.google.com", "connect.facebook.net", "facebook.net", "amazon-adsystem.com",
        "adsrvr.org", "criteo.com", "taboola.com", "outbrain.com", "scorecardresearch.com",
        "quantserve.com", "adnxs.com", "pubmatic.com", "rubiconproject.com", "openx.net",
        "33across.com", "sharethrough.com", "moatads.com", "hotjar.com", "mouseflow.com",
        "fullstory.com", "segment.io", "segment.com", "mixpanel.com", "amplitude.com",
        "branch.io", "appsflyer.com", "adjust.com", "kochava.com", "newrelic.com",
        "bugsnag.com", "sentry.io", "clarity.ms",
    };
}