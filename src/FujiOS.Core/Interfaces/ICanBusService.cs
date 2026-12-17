namespace FujiOS.Core.Interfaces;

using FujiOS.Core.Models;

/// <summary>
/// CAN Bus service interface - implemented by BLE, Serial, SocketCAN backends
/// </summary>
public interface ICanBusService : IAsyncDisposable
{
    /// <summary>Fired when a raw CAN frame is received</summary>
    event Action<CanFrame> FrameReceived;

    /// <summary>Fired when a parsed J1939 signal is updated</summary>
    event Action<J1939Signal> SignalUpdated;

    /// <summary>Current connection state</summary>
    ConnectionState State { get; }

    /// <summary>Device/interface identifier</summary>
    string DeviceId { get; }

    /// <summary>Start listening for CAN frames</summary>
    Task<bool> StartAsync(CancellationToken ct = default);

    /// <summary>Stop listening</summary>
    Task StopAsync(CancellationToken ct = default);

    /// <summary>Send a CAN frame (if supported by hardware)</summary>
    Task<bool> SendAsync(CanFrame frame, CancellationToken ct = default);

    /// <summary>Get latest cached value for a signal</summary>
    J1939Signal? GetLatestSignal(uint pgn, uint spn);

    /// <summary>Get all cached signals</summary>
    IReadOnlyDictionary<(uint Pgn, uint Spn), J1939Signal> GetAllSignals();
}

public enum ConnectionState
{
    Disconnected,
    Connecting,
    Connected,
    Reconnecting,
    Error,
    Disposed
}

/// <summary>
/// GPS Service interface
/// </summary>
public interface IGpsService : IAsyncDisposable
{
    event Action<GpsFix> FixReceived;
    event Action<GpsStatus> StatusChanged;

    GpsFix? LatestFix { get; }
    GpsStatus Status { get; }

    Task<bool> StartAsync(CancellationToken ct = default);
    Task StopAsync(CancellationToken ct = default);
}

public readonly record struct GpsFix(
    double Latitude,
    double Longitude,
    double Altitude,
    double SpeedKmh,
    double Heading,
    double Hdop,
    int Satellites,
    DateTime Timestamp,
    FixQuality Quality = FixQuality.NoFix
);

public enum FixQuality : byte
{
    NoFix = 0,
    GpsFix = 1,
    DgpsFix = 2,
    PpsFix = 3,
    RtkFix = 4,
    RtkFloat = 5,
    Estimated = 6,
    Manual = 7,
    Simulation = 8
}

public readonly record struct GpsStatus(
    bool IsActive,
    string? PortName,
    int BaudRate,
    string? ErrorMessage
);

/// <summary>
/// Power/Ignition service interface
/// </summary>
public interface IPowerService : IAsyncDisposable
{
    event Action<bool> IgnitionChanged;  // true = ON (ACC/RUN), false = OFF
    event Action<PowerEvent> PowerEvent;

    bool IsIgnitionOn { get; }
    bool IsOnExternalPower { get; }
    double BatteryPercent { get; }
    TimeSpan? EstimatedTimeRemaining { get; }

    Task<bool> RequestShutdownAsync(TimeSpan delay, string reason);
    Task CancelShutdownAsync();
}

public enum PowerEvent
{
    IgnitionOn,
    IgnitionOff,
    ExternalPowerConnected,
    ExternalPowerDisconnected,
    BatteryLow,
    BatteryCritical,
    ShutdownRequested,
    ShutdownCancelled,
    EnteringSleep,
    WakingUp
}

/// <summary>
/// Network connectivity service
/// </summary>
public interface INetworkService : IAsyncDisposable
{
    event Action<NetworkStatus> StatusChanged;

    NetworkStatus CurrentStatus { get; }
    IReadOnlyList<NetworkInterface> Interfaces { get; }

    Task<bool> ConnectWifiAsync(string ssid, string password);
    Task<bool> DisconnectWifiAsync();
    Task<bool> SetHotspotAsync(string ssid, string password, bool enabled);
}

public readonly record struct NetworkStatus(
    bool IsConnected,
    bool IsInternetReachable,
    NetworkType PrimaryType,
    string? PrimaryInterface,
    double SignalStrength,  // 0-100
    string? Ssid,
    string? Carrier
);

public enum NetworkType
{
    None,
    Ethernet,
    Wifi,
    Cellular,
    Bluetooth,
    Other
}

public readonly record struct NetworkInterface(
    string Name,
    string Description,
    NetworkType Type,
    bool IsConnected,
    double SignalStrength,
    string? IpAddress,
    string? MacAddress
);

/// <summary>
/// Application hosting interface for plugin apps
/// </summary>
public interface IAppHost
{
    event Action<string, AppLifecycleEvent> AppLifecycleChanged;

    IReadOnlyList<AppManifest> InstalledApps { get; }
    AppManifest? GetApp(string appId);

    Task<bool> LaunchAsync(string appId, AppLaunchOptions? options = null);
    Task<bool> CloseAsync(string appId);
    Task<bool> SplitViewAsync(string primaryAppId, string secondaryAppId, double primaryRatio = 0.7);

    /// <summary>Embed an app's view into a host container</summary>
    Task<FrameworkElement?> CreateViewAsync(string appId, Dictionary<string, object>? parameters = null);
}

public readonly record struct AppManifest(
    string AppId,
    string DisplayName,
    string Description,
    string Version,
    string Author,
    string IconPath,
    string EntryPoint,        // Full type name of IApp implementation
    AppCategory Category,
    bool SupportsSplitView,
    bool RequiresIgnitionOn,
    string[] RequiredPermissions
);

public enum AppCategory
{
    System,
    Navigation,
    Media,
    Communication,
    Vehicle,
    Camera,
    Settings,
    Diagnostic,
    Custom
}

public readonly record struct AppLaunchOptions(
    Dictionary<string, object> Parameters,
    bool NewInstance,
    bool InSplitView,
    double? SplitRatio
);

public enum AppLifecycleEvent
{
    Launching,
    Running,
    Suspending,
    Resuming,
    Closing,
    Crashed
}

/// <summary>
/// Settings storage interface
/// </summary>
public interface ISettingsStore
{
    T? Get<T>(string key, T? defaultValue = default);
    void Set<T>(string key, T value);
    void Remove(string key);
    bool Exists(string key);
    IEnumerable<string> GetAllKeys();
    Task SaveAsync();
    Task LoadAsync();
}

/// <summary>
/// Logging interface (thin wrapper over Serilog/ILogger)
/// </summary>
public interface IAppLogger
{
    void Debug(string message, params object[] args);
    void Information(string message, params object[] args);
    void Warning(string message, params object[] args);
    void Error(Exception ex, string message, params object[] args);
    void Error(string message, params object[] args);
    IDisposable BeginScope(string name, params object[] properties);
}