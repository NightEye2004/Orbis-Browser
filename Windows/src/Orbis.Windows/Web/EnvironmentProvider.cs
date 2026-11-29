using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;

namespace Orbis.Windows.Web;

/// <summary>Owns the single CoreWebView2Environment (one user-data folder) for the app.</summary>
public sealed class EnvironmentProvider
{
    public static string UserDataFolder { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Orbis", "WebView2");

    private static readonly Task<CoreWebView2Environment> Lazy = CreateAsync();

    public static Task<CoreWebView2Environment> GetAsync() => Lazy;

    private static async Task<CoreWebView2Environment> CreateAsync()
    {
        Directory.CreateDirectory(UserDataFolder);
        return await CoreWebView2Environment.CreateAsync();
    }
}