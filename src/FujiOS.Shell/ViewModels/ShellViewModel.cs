namespace FujiOS.Shell.ViewModels;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FujiOS.Core.Interfaces;
using FujiOS.Core.Models;
using Microsoft.Extensions.Logging;
using System.Collections.ObjectModel;

/// <summary>
/// Shell ViewModel - Manages overall app state, status bar, navigation
/// </summary>
public sealed partial class ShellViewModel : ObservableObject
{
    private readonly ILogger<ShellViewModel> _logger;
    private readonly ICanBusService _canBus;
    private readonly IGpsService _gps;
    private readonly IPowerService _power;
    private readonly INetworkService _network;

    public ShellViewModel(
        ILogger<ShellViewModel> logger,
        ICanBusService canBus,
        IGpsService gps,
        IPowerService power,
        INetworkService network)
    {
        _logger = logger;
        _canBus = canBus;
        _gps = gps;
        _power = power;
        _network = network;

        // Subscribe to service events
        _canBus.FrameReceived += OnCanFrameReceived;
        _gps.FixReceived += OnGpsFixReceived;
        _power.IgnitionChanged += OnIgnitionChanged;
        _power.PowerEvent += OnPowerEvent;
        _network.StatusChanged += OnNetworkStatusChanged;

        // Initialize status
        CanBusState = _canBus.State;
        GpsState = _gps.Status.IsActive ? ConnectionState.Connected : ConnectionState.Disconnected;
        BluetoothState = ConnectionState.Disconnected; // TODO: Bluetooth service
        WifiState = _network.CurrentStatus.IsConnected ? ConnectionState.Connected : ConnectionState.Disconnected;
        BatteryPercent = _power.BatteryPercent;
        IsIgnitionOn = _power.IsIgnitionOn;

        // Start status update timer
        _ = UpdateStatusLoopAsync();
    }

    // Status Bar Properties
    [ObservableProperty]
    private ConnectionState _canBusState = ConnectionState.Disconnected;

    [ObservableProperty]
    private ConnectionState _gpsState = ConnectionState.Disconnected;

    [ObservableProperty]
    private ConnectionState _bluetoothState = ConnectionState.Disconnected;

    [ObservableProperty]
    private ConnectionState _wifiState = ConnectionState.Disconnected;

    [ObservableProperty]
    private double _batteryPercent = 1.0;

    [ObservableProperty]
    private bool _isIgnitionOn = false;

    [ObservableProperty]
    private string _wifiSsid = "Not connected";

    [ObservableProperty]
    private string _bluetoothDevice = "Disconnected";

    [ObservableProperty]
    private bool _wifiEnabled = true;

    [ObservableProperty]
    private bool _bluetoothEnabled = true;

    [ObservableProperty]
    private bool _nightMode = true;

    [ObservableProperty]
    private double _brightness = 0.8;

    [ObservableProperty]
    private double _volume = 0.7;

    // CAN Data Cache (for widgets)
    public ObservableCollection<J1939Signal> LiveSignals { get; } = new();

    // Event Handlers
    private void OnCanFrameReceived(CanFrame frame)
    {
        // Update CAN state
        CanBusState = _canBus.State;
    }

    private void OnGpsFixReceived(GpsFix fix)
    {
        GpsState = fix.Quality >= FixQuality.GpsFix ? ConnectionState.Connected : ConnectionState.Connecting;
    }

    private void OnIgnitionChanged(bool isOn)
    {
        IsIgnitionOn = isOn;
        _logger.LogInformation("Ignition changed: {State}", isOn ? "ON" : "OFF");
    }

    private void OnPowerEvent(PowerEvent evt)
    {
        _logger.LogInformation("Power event: {Event}", evt);
    }

    private void OnNetworkStatusChanged(NetworkStatus status)
    {
        WifiState = status.IsConnected ? ConnectionState.Connected : ConnectionState.Disconnected;
        WifiSsid = status.Ssid ?? "Not connected";
    }

    // Background status update loop
    private async Task UpdateStatusLoopAsync()
    {
        while (true)
        {
            await Task.Delay(TimeSpan.FromSeconds(5));

            // Update battery
            BatteryPercent = _power.BatteryPercent;

            // Update live signals from CAN cache
            var signals = _canBus.GetAllSignals();
            foreach (var kvp in signals)
            {
                // Update UI collection (thread-safe via ObservableCollection on UI thread)
                // In production, use dispatcher
            }
        }
    }

    [RelayCommand]
    private void ActivateVoiceCommand()
    {
        _logger.LogInformation("Voice command activated");
        // TODO: Implement voice recognition
    }

    [RelayCommand]
    private async Task ToggleWifiAsync()
    {
        WifiEnabled = !WifiEnabled;
        if (WifiEnabled)
        {
            await _network.ConnectWifiAsync("DefaultSSID", "password"); // TODO: Use saved credentials
        }
        else
        {
            await _network.DisconnectWifiAsync();
        }
    }

    [RelayCommand]
    private async Task ToggleBluetoothAsync()
    {
        BluetoothEnabled = !BluetoothEnabled;
        // TODO: Bluetooth service
    }

    [RelayCommand]
    private void ToggleNightMode()
    {
        NightMode = !NightMode;
        // TODO: Apply theme
    }
}