namespace FujiOS.Shell;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.UI.Xaml;
using Microsoft.UI.Dispatching;
using Serilog;
using FujiOS.Core.Extensions;
using FujiOS.Core.Interfaces;
using FujiOS.Hardware.Ble;
using FujiOS.Hardware.Can;
using FujiOS.Services.CanBus;
using FujiOS.Services.Gps;
using FujiOS.Services.Power;
using FujiOS.Services.Network;
using FujiOS.Services.Update;
using FujiOS.Apps.Excavator;
using FujiOS.Apps.Navigator;
using FujiOS.Apps.Media;
using FujiOS.Apps.Camera;
using FujiOS.Apps.Settings;

/// <summary>
/// Main Application Class - WinUI 3 Single-threaded Apartment
/// </summary>
public sealed partial class App : Application
{
    public static IHost? Host { get; private set; }
    public static IServiceProvider? Services => Host?.Services;
    public static DispatcherQueue? UIQueue => DispatcherQueue.GetForCurrentThread();

    public App()
    {
        InitializeComponent();
        UnhandledException += OnUnhandledException;
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        // Build Host with DI
        Host = CreateHostBuilder().Build();

        // Initialize Serilog
        Host.UseFujiOSLogging("FujiOS.Shell");

        // Start hosted services (CAN, GPS, Power, Network, Update)
        Host.StartAsync().GetAwaiter().GetResult();

        // Create main window
        var window = new MainWindow();
        window.Activate();

        // Navigate to Shell
        if (window.Content is Frame rootFrame)
        {
            rootFrame.Navigate(typeof(ShellPage));
        }
    }

    private static IHostBuilder CreateHostBuilder()
    {
        return Microsoft.Extensions.Hosting.Host.CreateDefaultBuilder()
            .ConfigureServices((context, services) =>
            {
                // Core
                services.AddFujiOSCore("FujiOS.Shell");

                // Options
                services.Configure<BleCanOptions>(context.Configuration.GetSection("BleCan"));
                services.Configure<CanBusOptions>(context.Configuration.GetSection("CanBus"));
                services.Configure<GpsOptions>(context.Configuration.GetSection("Gps"));
                services.Configure<PowerOptions>(context.Configuration.GetSection("Power"));
                services.Configure<NetworkOptions>(context.Configuration.GetSection("Network"));
                services.Configure<UpdateOptions>(context.Configuration.GetSection("Update"));

                // Hardware Services
                services.AddSingleton<ICanBusService, BleCanBusService>();
                services.AddSingleton<IGpsService, NmeaGpsService>();
                services.AddSingleton<IPowerService, GpioPowerService>();
                services.AddSingleton<INetworkService, WindowsNetworkService>();

                // Parsers
                services.AddSingleton<J1939Parser>();

                // Background Services (Windows Services)
                services.AddHostedService<CanBusBackgroundService>();
                services.AddHostedService<GpsBackgroundService>();
                services.AddHostedService<PowerBackgroundService>();
                services.AddHostedService<NetworkBackgroundService>();
                services.AddHostedService<UpdateBackgroundService>();

                // App Host
                services.AddSingleton<IAppHost, AppHost>();

                // ViewModels
                services.AddTransient<ShellViewModel>();
                services.AddTransient<HomeViewModel>();
                services.AddTransient<ExcavatorViewModel>();
                services.AddTransient<NavigatorViewModel>();
                services.AddTransient<MediaViewModel>();
                services.AddTransient<CameraViewModel>();
                services.AddTransient<SettingsViewModel>();

                // Views/Pages
                services.AddTransient<ShellPage>();
                services.AddTransient<HomePage>();
                services.AddTransient<ExcavatorPage>();
                services.AddTransient<NavigatorPage>();
                services.AddTransient<MediaPage>();
                services.AddTransient<CameraPage>();
                services.AddTransient<SettingsPage>();
                services.AddTransient<SplitViewPage>();
                services.AddTransient<QuickSettingsFlyout>();
            })
            .UseFujiOSLogging("FujiOS.Shell");
    }

    private void OnUnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
    {
        Log.Fatal(e.Exception, "Unhandled exception in FujiOS Shell");
        e.Handled = true;
    }
}