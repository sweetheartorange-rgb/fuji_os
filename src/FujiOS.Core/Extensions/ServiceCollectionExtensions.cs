namespace FujiOS.Core.Extensions;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Events;

/// <summary>
/// Common DI extensions for FujiOS projects
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>Add FujiOS core services (logging, config, settings)</summary>
    public static IServiceCollection AddFujiOSCore(this IServiceCollection services, string appName = "FujiOS")
    {
        // Logging
        services.AddLogging(builder =>
        {
            builder.ClearProviders();
            builder.AddSerilog(dispose: true);
        });

        // Configuration
        services.AddSingleton<ISettingsStore, JsonSettingsStore>();

        // HTTP Client factory
        services.AddHttpClient();

        return services;
    }

    /// <summary>Configure Serilog for file + console output</summary>
    public static IHostBuilder UseFujiOSLogging(this IHostBuilder builder, string appName = "FujiOS", string? logPath = null)
    {
        return builder.UseSerilog((ctx, services, config) =>
        {
            var basePath = logPath ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                appName, "Logs");

            Directory.CreateDirectory(basePath);

            config
                .MinimumLevel.Debug()
                .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
                .MinimumLevel.Override("System", LogEventLevel.Warning)
                .Enrich.FromLogContext()
                .Enrich.WithMachineName()
                .Enrich.WithProcessId()
                .Enrich.WithThreadId()
                .WriteTo.Console(
                    outputTemplate: "[{Timestamp:HH:mm:ss.fff} {Level:u3}] {SourceContext}: {Message:lj}{NewLine}{Exception}",
                    theme: Serilog.Sinks.SystemConsole.Themes.AnsiConsoleTheme.Code)
                .WriteTo.File(
                    path: Path.Combine(basePath, $"{appName}-.log"),
                    rollingInterval: RollingInterval.Day,
                    retainedFileCountLimit: 30,
                    outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] {SourceContext} {Message:lj}{NewLine}{Exception}",
                    buffered: true,
                    flushToDiskInterval: TimeSpan.FromSeconds(5))
                .WriteTo.File(
                    path: Path.Combine(basePath, $"{appName}-errors-.log"),
                    rollingInterval: RollingInterval.Day,
                    retainedFileCountLimit: 90,
                    restrictedToMinimumLevel: LogEventLevel.Error,
                    outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] {SourceContext} {Message:lj}{NewLine}{Exception}");
        });
    }

    /// <summary>Add hardware services (CAN, GPS, Power, Network)</summary>
    public static IServiceCollection AddFujiOSHardware(this IServiceCollection services)
    {
        services.AddSingleton<ICanBusService, BleCanBusService>();
        services.AddSingleton<IGpsService, NmeaGpsService>();
        services.AddSingleton<IPowerService, GpioPowerService>();
        services.AddSingleton<INetworkService, WindowsNetworkService>();

        return services;
    }

    /// <summary>Add background services as hosted services</summary>
    public static IServiceCollection AddFujiOSServices(this IServiceCollection services)
    {
        services.AddHostedService<CanBusBackgroundService>();
        services.AddHostedService<GpsBackgroundService>();
        services.AddHostedService<PowerBackgroundService>();
        services.AddHostedService<NetworkBackgroundService>();
        services.AddHostedService<UpdateBackgroundService>();

        return services;
    }
}

/// <summary>
/// Simple JSON-based settings store
/// </summary>
public class JsonSettingsStore : ISettingsStore
{
    private readonly string _filePath;
    private readonly Dictionary<string, object> _data = new();
    private readonly SemaphoreSlim _lock = new(1, 1);
    private bool _loaded;

    public JsonSettingsStore(string? fileName = null)
    {
        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "FujiOS");
        Directory.CreateDirectory(dir);
        _filePath = Path.Combine(dir, fileName ?? "settings.json");
    }

    public T? Get<T>(string key, T? defaultValue = default)
    {
        EnsureLoaded();
        lock (_data)
        {
            if (_data.TryGetValue(key, out var value) && value is T typed)
                return typed;
            return defaultValue;
        }
    }

    public void Set<T>(string key, T value)
    {
        EnsureLoaded();
        lock (_data)
        {
            _data[key] = value!;
        }
    }

    public void Remove(string key)
    {
        EnsureLoaded();
        lock (_data)
        {
            _data.Remove(key);
        }
    }

    public bool Exists(string key)
    {
        EnsureLoaded();
        lock (_data)
        {
            return _data.ContainsKey(key);
        }
    }

    public IEnumerable<string> GetAllKeys()
    {
        EnsureLoaded();
        lock (_data)
        {
            return _data.Keys.ToArray();
        }
    }

    public async Task SaveAsync()
    {
        await _lock.WaitAsync();
        try
        {
            EnsureLoaded();
            var json = System.Text.Json.JsonSerializer.Serialize(_data, new System.Text.Json.JsonSerializerOptions
            {
                WriteIndented = true
            });
            await File.WriteAllTextAsync(_filePath, json);
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task LoadAsync()
    {
        await _lock.WaitAsync();
        try
        {
            if (File.Exists(_filePath))
            {
                var json = await File.ReadAllTextAsync(_filePath);
                var data = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, object>>(json);
                if (data != null)
                {
                    _data.Clear();
                    foreach (var kvp in data)
                        _data[kvp.Key] = kvp.Value;
                }
            }
            _loaded = true;
        }
        finally
        {
            _lock.Release();
        }
    }

    private void EnsureLoaded()
    {
        if (!_loaded)
        {
            LoadAsync().GetAwaiter().GetResult();
        }
    }
}