namespace FujiOS.Apps.Excavator.ViewModels;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FujiOS.Core.Interfaces;
using FujiOS.Core.Models;
using Microsoft.Extensions.Logging;
using System.Collections.ObjectModel;

/// <summary>
/// Excavator Monitor ViewModel - Bobcat E37 J1939 Data Display
/// </summary>
public sealed partial class ExcavatorViewModel : ObservableObject
{
    private readonly ILogger<ExcavatorViewModel> _logger;
    private readonly ICanBusService _canBus;
    private readonly DispatcherTimer _updateTimer;

    public ExcavatorViewModel(ILogger<ExcavatorViewModel> logger, ICanBusService canBus)
    {
        _logger = logger;
        _canBus = canBus;

        _updateTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
        _updateTimer.Tick += OnUpdateTimer;
        _updateTimer.Start();

        // Subscribe to live signals
        _canBus.SignalUpdated += OnSignalUpdated;

        // Initialize alert list
        ActiveAlerts = new ObservableCollection<AlertViewModel>();
    }

    // Engine Parameters
    [ObservableProperty]
    private double _engineRpm = 0;

    [ObservableProperty]
    private double _coolantTemp = 0;

    [ObservableProperty]
    private double _fuelLevel = 0;

    [ObservableProperty]
    private double _engineHours = 0;

    [ObservableProperty]
    private double _vehicleSpeed = 0;

    [ObservableProperty]
    private double _totalHours = 0;

    [ObservableProperty]
    private double _nextServiceHours = 0;

    // Hydraulic Pressures (MPa)
    [ObservableProperty]
    private double _pumpPressureMpa = 0;

    [ObservableProperty]
    private double _boomPressureMpa = 0;

    [ObservableProperty]
    private double _armPressureMpa = 0;

    [ObservableProperty]
    private double _bucketPressureMpa = 0;

    [ObservableProperty]
    private double _swingPressureMpa = 0;

    [ObservableProperty]
    private double _travelPressureMpa = 0;

    // Alerts
    public ObservableCollection<AlertViewModel> ActiveAlerts { get; }

    public bool HasActiveAlerts => ActiveAlerts.Count > 0;

    // Signal Quality Indicators
    public ObservableCollection<SignalQualityViewModel> SignalQualities { get; } = new();

    private void OnSignalUpdated(J1939Signal signal)
    {
        // Update values on UI thread via dispatcher if needed
        // Values are updated in timer tick from cache
    }

    private void OnUpdateTimer(object? sender, object e)
    {
        UpdateFromCache();
        CheckAlerts();
    }

    private void UpdateFromCache()
    {
        var signals = _canBus.GetAllSignals();

        // Engine Speed (SPN 190, PGN 65266)
        if (signals.TryGetValue((65266, 190), out var rpm))
            EngineRpm = rpm.PhysicalValue;

        // Coolant Temp (SPN 110, PGN 65265)
        if (signals.TryGetValue((65265, 110), out var temp))
            CoolantTemp = temp.PhysicalValue;

        // Fuel Level (SPN 96, PGN 65263)
        if (signals.TryGetValue((65263, 96), out var fuel))
            FuelLevel = fuel.PhysicalValue;

        // Engine Hours (SPN 247, PGN 65253)
        if (signals.TryGetValue((65253, 247), out var hours))
        {
            EngineHours = hours.PhysicalValue;
            TotalHours = hours.PhysicalValue;
            NextServiceHours = Math.Ceiling(hours.PhysicalValue / 250) * 250; // Every 250 hours
        }

        // Vehicle Speed (SPN 84, PGN 65265)
        if (signals.TryGetValue((65265, 84), out var speed))
            VehicleSpeed = speed.PhysicalValue;

        // Hydraulic Pressures (Proprietary PGNs - from BLE log analysis)
        if (signals.TryGetValue((61184, 520200), out var pump))
            PumpPressureMpa = pump.PhysicalValue / 1000.0; // kPa to MPa

        if (signals.TryGetValue((61184, 520201), out var boom))
            BoomPressureMpa = boom.PhysicalValue / 1000.0;

        if (signals.TryGetValue((61184, 520202), out var arm))
            ArmPressureMpa = arm.PhysicalValue / 1000.0;

        if (signals.TryGetValue((61184, 520203), out var bucket))
            BucketPressureMpa = bucket.PhysicalValue / 1000.0;

        if (signals.TryGetValue((61185, 520210), out var swing))
            SwingPressureMpa = swing.PhysicalValue / 1000.0;

        if (signals.TryGetValue((61185, 520211), out var travel))
            TravelPressureMpa = travel.PhysicalValue / 1000.0;

        // Update signal qualities
        UpdateSignalQualities(signals);
    }

    private void UpdateSignalQualities(IReadOnlyDictionary<(uint, uint), J1939Signal> signals)
    {
        var keys = new[]
        {
            (65266u, 190u, "Engine RPM"),
            (65265u, 110u, "Coolant Temp"),
            (65263u, 96u, "Fuel Level"),
            (65253u, 247u, "Engine Hours"),
            (65265u, 84u, "Speed"),
            (61184u, 520200u, "Pump Pressure"),
            (61184u, 520201u, "Boom Pressure"),
            (61184u, 520202u, "Arm Pressure"),
            (61184u, 520203u, "Bucket Pressure"),
            (61185u, 520210u, "Swing Pressure"),
            (61185u, 520211u, "Travel Pressure"),
        };

        foreach (var (pgn, spn, name) in keys)
        {
            var existing = SignalQualities.FirstOrDefault(s => s.Pgn == pgn && s.Spn == spn);
            if (signals.TryGetValue((pgn, spn), out var signal))
            {
                if (existing == null)
                {
                    SignalQualities.Add(new SignalQualityViewModel
                    {
                        Name = name,
                        Pgn = pgn,
                        Spn = spn,
                        Quality = signal.Quality,
                        LastUpdate = signal.Timestamp
                    });
                }
                else
                {
                    existing.Quality = signal.Quality;
                    existing.LastUpdate = signal.Timestamp;
                }
            }
            else if (existing != null)
            {
                existing.Quality = SignalQuality.Unavailable;
            }
        }
    }

    private void CheckAlerts()
    {
        ActiveAlerts.Clear();

        // Coolant Overheat
        if (CoolantTemp > 105)
            ActiveAlerts.Add(new AlertViewModel { Severity = SignalQuality.Invalid, Message = $"⚠ Coolant Overheat: {CoolantTemp:F0}°C" });
        else if (CoolantTemp > 95)
            ActiveAlerts.Add(new AlertViewModel { Severity = SignalQuality.Substitute, Message = $"⚠ Coolant High: {CoolantTemp:F0}°C" });

        // Low Fuel
        if (FuelLevel < 15)
            ActiveAlerts.Add(new AlertViewModel { Severity = SignalQuality.Invalid, Message = $"⛽ Low Fuel: {FuelLevel:F0}%" });
        else if (FuelLevel < 30)
            ActiveAlerts.Add(new AlertViewModel { Severity = SignalQuality.Substitute, Message = $"⛽ Fuel Low: {FuelLevel:F0}%" });

        // Hydraulic Overpressure
        if (PumpPressureMpa > 35)
            ActiveAlerts.Add(new AlertViewModel { Severity = SignalQuality.Invalid, Message = $"🔧 Pump Overpressure: {PumpPressureMpa:F1} MPa" });
        else if (PumpPressureMpa > 30)
            ActiveAlerts.Add(new AlertViewModel { Severity = SignalQuality.Substitute, Message = $"🔧 Pump High Pressure: {PumpPressureMpa:F1} MPa" });

        // Engine RPM Redline
        if (EngineRpm > 2400)
            ActiveAlerts.Add(new AlertViewModel { Severity = SignalQuality.Invalid, Message = $"🔴 Engine Over-speed: {EngineRpm:F0} RPM" });
        else if (EngineRpm > 2200)
            ActiveAlerts.Add(new AlertViewModel { Severity = SignalQuality.Substitute, Message = $"🔴 Engine High RPM: {EngineRpm:F0} RPM" });

        // Service Due
        if (EngineHours > 0 && EngineHours >= NextServiceHours - 10)
            ActiveAlerts.Add(new AlertViewModel { Severity = SignalQuality.Substitute, Message = $"🔧 Service Due: {EngineHours:F0}h / {NextServiceHours:F0}h" });

        // CAN Disconnected
        if (_canBus.State != ConnectionState.Connected)
            ActiveAlerts.Add(new AlertViewModel { Severity = SignalQuality.Invalid, Message = $"📡 CAN Bus: {_canBus.State}" });

        OnPropertyChanged(nameof(HasActiveAlerts));
    }

    [RelayCommand]
    private void DismissAlerts()
    {
        ActiveAlerts.Clear();
    }
}

/// <summary>
/// Alert ViewModel
/// </summary>
public sealed partial class AlertViewModel : ObservableObject
{
    [ObservableProperty]
    private SignalQuality _severity = SignalQuality.Good;

    [ObservableProperty]
    private string _message = "";
}

/// <summary>
/// Signal Quality ViewModel for diagnostics
/// </summary>
public sealed partial class SignalQualityViewModel : ObservableObject
{
    [ObservableProperty]
    private string _name = "";

    [ObservableProperty]
    private uint _pgn;

    [ObservableProperty]
    private uint _spn;

    [ObservableProperty]
    private SignalQuality _quality = SignalQuality.Unavailable;

    [ObservableProperty]
    private DateTime _lastUpdate = DateTime.MinValue;
}