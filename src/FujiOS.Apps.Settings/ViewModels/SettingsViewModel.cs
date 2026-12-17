namespace FujiOS.Apps.Settings.ViewModels;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FujiOS.Core.Interfaces;
using Microsoft.Extensions.Logging;

/// <summary>
/// Settings ViewModel - System Configuration
/// </summary>
public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly ILogger<SettingsViewModel> _logger;
    private readonly ISettingsStore _settings;
    private readonly ICanBusService _canBus;
    private readonly IPowerService _power;
    private readonly INetworkService _network;

    public SettingsViewModel(
        ILogger<SettingsViewModel> logger,
        ISettingsStore settings,
        ICanBusService canBus,
        IPowerService power,
        INetworkService network)
    {
        _logger = logger;
        _settings = settings;
        _canBus = canBus;
        _power = power;
        _network = network;

        LoadSettings();
    }

    // Display
    [ObservableProperty]
    private bool _nightMode = true;

    [ObservableProperty]
    private double _brightness = 0.8;

    [ObservableProperty]
    private bool _showGuidelines = true;

    // Connectivity
    [ObservableProperty]
    private bool _wifiEnabled = true;

    [ObservableProperty]
    private string _wifiStatus = "Disconnected";

    [ObservableProperty]
    private bool _bluetoothEnabled = true;

    [ObservableProperty]
    private string _bluetoothStatus = "Disconnected";

    // CAN Bus
    [ObservableProperty]
    private bool _canBusEnabled = true;

    [ObservableProperty]
    private string _canBusStatus = "Disconnected";

    [ObservableProperty]
    private string _bleDeviceName = "E37";

    // Power
    [ObservableProperty]
    private double _batteryPercent = 1.0;

    [ObservableProperty]
    private bool _isIgnitionOn = false;

    [ObservableProperty]
    private string _ignitionStatus = "OFF";

    [ObservableProperty]
    private int _shutdownDelayMinutes = 5;

    // System
    [ObservableProperty]
    private string _appVersion = "1.0.0";

    private void LoadSettings()
    {
        NightMode = _settings.Get("NightMode", true);
        Brightness = _settings.Get("Brightness", 0.8);
        ShowGuidelines = _settings.Get("ShowGuidelines", true);
        WifiEnabled = _settings.Get("WifiEnabled", true);
        BluetoothEnabled = _settings.Get("BluetoothEnabled", true);
        CanBusEnabled = _settings.Get("CanBusEnabled", true);
        BleDeviceName = _settings.Get("BleDeviceName", "E37");
        ShutdownDelayMinutes = _settings.Get("ShutdownDelayMinutes", 5);

        AppVersion = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "1.0.0";

        // Subscribe to live updates
        _power.IgnitionChanged += OnIgnitionChanged;
        _power.PowerEvent += OnPowerEvent;
        _network.StatusChanged += OnNetworkStatusChanged;
        _canBus.FrameReceived += (f) => CanBusStatus = _canBus.State.ToString();

        // Initial values
        BatteryPercent = _power.BatteryPercent;
        IsIgnitionOn = _power.IsIgnitionOn;
        IgnitionStatus = _power.IsIgnitionOn ? "ON" : "OFF";
        WifiStatus = _network.CurrentStatus.IsConnected ? $"Connected: {_network.CurrentStatus.Ssid}" : "Disconnected";
    }

    private void OnIgnitionChanged(bool isOn)
    {
        IsIgnitionOn = isOn;
        IgnitionStatus = isOn ? "ON" : "OFF";
    }

    private void OnPowerEvent(FujiOS.Core.Interfaces.PowerEvent evt)
    {
        if (evt == FujiOS.Core.Interfaces.PowerEvent.ExternalPowerConnected ||
            evt == FujiOS.Core.Interfaces.PowerEvent.ExternalPowerDisconnected)
        {
            BatteryPercent = _power.BatteryPercent;
        }
    }

    private void OnNetworkStatusChanged(FujiOS.Core.Interfaces.NetworkStatus status)
    {
        WifiStatus = status.IsConnected ? $"Connected: {status.Ssid}" : "Disconnected";
    }

    [RelayCommand]
    private async Task WifiSettingsAsync()
    {
        // TODO: Open WiFi settings page
        _logger.LogInformation("Open WiFi settings");
    }

    [RelayCommand]
    private async Task BluetoothSettingsAsync()
    {
        _logger.LogInformation("Open Bluetooth settings");
    }

    [RelayCommand]
    private async Task ScanBleAsync()
    {
        _logger.LogInformation("Scanning for BLE devices...");
        CanBusStatus = "Scanning...";
        await Task.Delay(5000);
        CanBusStatus = _canBus.State.ToString();
    }

    [RelayCommand]
    private async Task ViewCanLogAsync()
    {
        _logger.LogInformation("View CAN log");
        // TODO: Open log viewer
    }

    [RelayCommand]
    private async Task CheckUpdatesAsync()
    {
        _logger.LogInformation("Checking for updates...");
        // TODO: Trigger update service
    }

    [RelayCommand]
    private void ViewLogs()
    {
        var logPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "FujiOS", "Logs");
        try { Process.Start(new ProcessStartInfo(logPath) { UseShellExecute = true }); } catch { }
    }

    [RelayCommand]
    private void ExitKiosk()
    {
        _logger.LogWarning("Kiosk exit requested by user");
        Application.Current.Exit();
    }

    partial void OnNightModeChanged(bool value) => _settings.Set("NightMode", value);
    partial void OnBrightnessChanged(double value) => _settings.Set("Brightness", value);
    partial void OnShowGuidelinesChanged(bool value) => _settings.Set("ShowGuidelines", value);
    partial void OnWifiEnabledChanged(bool value) => _settings.Set("WifiEnabled", value);
    partial void OnBluetoothEnabledChanged(bool value) => _settings.Set("BluetoothEnabled", value);
    partial void OnCanBusEnabledChanged(bool value) => _settings.Set("CanBusEnabled", value);
    partial void OnBleDeviceNameChanged(string value) => _settings.Set("BleDeviceName", value);
    partial void OnShutdownDelayMinutesChanged(int value) => _settings.Set("ShutdownDelayMinutes", value);
}