using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Orbis.Windows.Services;
using Orbis.Windows.ViewModels;
using Orbis.Windows.Web;
using System;
using System.Threading.Tasks;

namespace Orbis.Windows;

public partial class App : Application
{
    private ServiceProvider? _services;
    private Window? _window;

    public App()
    {
        this.InitializeComponent();
        Log.Write("App start");
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log.Write("Unhandled: " + e.ExceptionObject);
        TaskScheduler.UnobservedTaskException += (_, e) => { Log.Write("Unobserved: " + e.Exception); e.SetObserved(); };
        this.UnhandledException += (_, e) => Log.Write("UI Unhandled: " + e.Exception);
        var collection = new ServiceCollection();
        collection.AddSingleton<SettingsStore>();
        collection.AddSingleton<SessionStore>();
        collection.AddSingleton<HistoryStore>();
        collection.AddSingleton<BookmarkStore>();
        collection.AddSingleton<AdBlockService>();
        collection.AddSingleton<DownloadStore>();
        collection.AddSingleton<EnvironmentProvider>();
        _services = collection.BuildServiceProvider();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        var settings = _services!.GetRequiredService<SettingsStore>();
        _window = new MainWindow(
            settings,
            _services!.GetRequiredService<SessionStore>(),
            _services!.GetRequiredService<HistoryStore>(),
            _services!.GetRequiredService<BookmarkStore>(),
            _services!.GetRequiredService<AdBlockService>(),
            _services!.GetRequiredService<DownloadStore>());
        _window.Activate();
    }
}