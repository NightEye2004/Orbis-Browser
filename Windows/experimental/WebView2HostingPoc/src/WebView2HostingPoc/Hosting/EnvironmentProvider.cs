using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;

namespace WebView2HostingPoc.Hosting;

/// <summary>
/// Owns the single <see cref="CoreWebView2Environment"/> for the whole PoC.
/// One user-data folder (UDF) => one browser process + children. All profiles
/// (regular, per-space, private) are created under this one environment.
/// </summary>
public sealed class EnvironmentProvider
{
    public static string UserDataFolder { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                     "WebView2HostingPoc");

    private static readonly Task<CoreWebView2Environment> Lazy = CreateAsync();

    public static Task<CoreWebView2Environment> GetAsync() => Lazy;

    private static async Task<CoreWebView2Environment> CreateAsync()
    {
        Directory.CreateDirectory(UserDataFolder);
        var options = new CoreWebView2EnvironmentOptions
        {
            AreBrowserExtensionsEnabled = false,
            IsCustomCrashReportingEnabled = true, // keep crash telemetry off during the PoC
        };
        // Passing an explicit UDF guarantees a single, known browser process.
        return await CoreWebView2Environment.CreateAsync(UserDataFolder, options);
    }

    /// <summary>Options for a named profile. Private => off-the-record (InPrivate) profile.</summary>
    public static CoreWebView2ControllerOptions CreateOptions(string profileName, bool inPrivate)
    {
        var opts = new CoreWebView2ControllerOptions
        {
            ProfileName = profileName,
            IsInPrivateModeEnabled = inPrivate,
        };
        return opts;
    }
}