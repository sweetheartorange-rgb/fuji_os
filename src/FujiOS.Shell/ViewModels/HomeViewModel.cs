namespace FujiOS.Shell.ViewModels;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FujiOS.Core.Interfaces;
using FujiOS.Core.Models;
using Microsoft.Extensions.Logging;
using System.Collections.ObjectModel;

/// <summary>
/// Home Page ViewModel - Widget Grid Dashboard
/// </summary>
public sealed partial class HomeViewModel : ObservableObject
{
    private readonly ILogger<HomeViewModel> _logger;
    private readonly ICanBusService _canBus;
    private readonly IGpsService _gps;
    private readonly IPowerService _power;

    public HomeViewModel(
        ILogger<HomeViewModel> logger,
        ICanBusService canBus,
        IGpsService gps,
        IPowerService power)
    {
        _logger = logger;
        _canBus = canBus;
        _gps = gps;
        _power = power;

        InitializeWidgets();
        _ = UpdateLiveDataAsync();
    }

    public ObservableCollection<WidgetViewModel> Widgets { get; } = new();

    private void InitializeWidgets()
    {
        Widgets.Add(new WidgetViewModel
        {
            Id = "excavator",
            Title = "Excavator",
            Icon = "\uE94B",           // Construction/Excavator
            IconColor = "#0099BC",     // Cyan
            Description = "Bobcat E37 Monitor",
            LaunchCommand = new RelayCommand(() => NavigateTo("ExcavatorPage")),
            HasLiveValue = true,
            LiveValue = "CONNECTING",
            LiveUnit = "",
            LiveValueColor = "#FFD600",
            HasStatus = true,
            StatusText = "CAN Bus",
            StatusColor = "#757575"
        });

        Widgets.Add(new WidgetViewModel
        {
            Id = "navigator",
            Title = "Navigation",
            Icon = "\uE707",           // Map
            IconColor = "#00E676",     // Green
            Description = "Offline Maps & GPS",
            LaunchCommand = new RelayCommand(() => NavigateTo("NavigatorPage")),
            HasLiveValue = true,
            LiveValue = "0",
            LiveUnit = "km/h",
            LiveValueColor = "#00E676",
            HasStatus = true,
            StatusText = "GPS",
            StatusColor = "#757575"
        });

        Widgets.Add(new WidgetViewModel
        {
            Id = "media",
            Title = "Media",
            Icon = "\uE911",           // Music
            IconColor = "#FFD600",     // Yellow
            Description = "Music & Video Player",
            LaunchCommand = new RelayCommand(() => NavigateTo("MediaPage")),
            HasLiveValue = false,
            HasStatus = true,
            StatusText = "Ready",
            StatusColor = "#00E676"
        });

        Widgets.Add(new WidgetViewModel
        {
            Id = "camera",
            Title = "Camera",
            Icon = "\uE722",           // Camera
            IconColor = "#FF9100",     // Orange
            Description = "Rear/360° View",
            LaunchCommand = new RelayCommand(() => NavigateTo("CameraPage")),
            HasLiveValue = false,
            HasStatus = true,
            StatusText = "USB",
            StatusColor = "#757575"
        });

        Widgets.Add(new WidgetViewModel
        {
            Id = "phone",
            Title = "Phone",
            Icon = "\uE717",           // Phone
            IconColor = "#00E5FF",     // Cyan
            Description = "Bluetooth Hands-free",
            LaunchCommand = new RelayCommand(() => NavigateTo("PhonePage")),
            HasLiveValue = false,
            HasStatus = true,
            StatusText = "BT",
            StatusColor = "#757575"
        });

        Widgets.Add(new WidgetViewModel
        {
            Id = "diagnostics",
            Title = "Diagnostics",
            Icon = "\uE7A1",           // Link/Connected
            IconColor = "#FF1744",     // Red
            Description = "DTC & System Health",
            LaunchCommand = new RelayCommand(() => NavigateTo("DiagnosticsPage")),
            HasLiveValue = true,
            LiveValue = "0",
            LiveUnit = "DTC",
            LiveValueColor = "#00E676",
            HasStatus = true,
            StatusText = "Scanning",
            StatusColor = "#FFD600"
        });

        Widgets.Add(new WidgetViewModel
        {
            Id = "settings",
            Title = "Settings",
            Icon = "\uE713",           // Settings
            IconColor = "#757575",     // Gray
            Description = "System Configuration",
            LaunchCommand = new RelayCommand(() => NavigateTo("SettingsPage")),
            HasLiveValue = false,
            HasStatus = true,
            StatusText = "System",
            StatusColor = "#757575"
        });

        Widgets.Add(new WidgetViewModel
        {
            Id = "power",
            Title = "Power",
            Icon = "\uEB00",           // Battery
            IconColor = "#FFD600",     // Yellow
            Description = "Battery & Ignition",
            LaunchCommand = new RelayCommand(() => NavigateTo("PowerPage")),
            HasLiveValue = true,
            LiveValue = "100",
            LiveUnit = "%",
            LiveValueColor = "#00E676",
            HasStatus = true,
            StatusText = "AC",
            StatusColor = "#00E676"
        });
    }

    private async Task UpdateLiveDataAsync()
    {
        while (true)
        {
            await Task.Delay(TimeSpan.FromSeconds(2));

            // Update Excavator widget
            var excavator = Widgets.FirstOrDefault(w => w.Id == "excavator");
            if (excavator != null)
            {
                var rpm = _canBus.GetLatestSignal(65266, 190); // Engine Speed
                var state = _canBus.State;

                if (rpm.HasValue)
                {
                    excavator.LiveValue = rpm.Value.PhysicalValue.ToString("F0");
                    excavator.LiveUnit = "RPM";
                    excavator.LiveValueColor = rpm.Value.PhysicalValue > 2000 ? "#FFD600" : "#00E676";
                }

                excavator.StatusText = state.ToString();
                excavator.StatusColor = state switch
                {
                    ConnectionState.Connected => "#00E676",
                    ConnectionState.Connecting => "#FFD600",
                    ConnectionState.Reconnecting => "#FF9100",
                    _ => "#FF1744"
                };
            }

            // Update Navigation widget
            var nav = Widgets.FirstOrDefault(w => w.Id == "navigator");
            if (nav != null && _gps.LatestFix is GpsFix fix)
            {
                nav.LiveValue = fix.SpeedKmh.ToString("F0");
                nav.StatusText = fix.Satellites + " SAT";
                nav.StatusColor = fix.Satellites >= 4 ? "#00E676" : "#FFD600";
            }

            // Update Diagnostics widget
            var diag = Widgets.FirstOrDefault(w => w.Id == "diagnostics");
            if (diag != null)
            {
                var dtc = _canBus.GetLatestSignal(65226, 1213); // DTC Lamp
                if (dtc.HasValue)
                {
                    var count = (int)dtc.Value.PhysicalValue;
                    diag.LiveValue = count.ToString();
                    diag.LiveValueColor = count > 0 ? "#FF1744" : "#00E676";
                    diag.StatusText = count > 0 ? "FAULT" : "OK";
                    diag.StatusColor = count > 0 ? "#FF1744" : "#00E676";
                }
            }

            // Update Power widget
            var power = Widgets.FirstOrDefault(w => w.Id == "power");
            if (power != null)
            {
                power.LiveValue = (_power.BatteryPercent * 100).ToString("F0");
                power.LiveValueColor = _power.BatteryPercent > 0.8 ? "#00E676" :
                                       _power.BatteryPercent > 0.5 ? "#FFD600" :
                                       _power.BatteryPercent > 0.2 ? "#FF9100" : "#FF1744";
                power.StatusText = _power.IsIgnitionOn ? "IGN ON" : "IGN OFF";
                power.StatusColor = _power.IsIgnitionOn ? "#00E676" : "#FF1744";
            }
        }
    }

    private void NavigateTo(string pageName)
    {
        // Navigation handled by ShellPage code-behind
        _logger.LogInformation("Navigate to: {Page}", pageName);
    }
}

/// <summary>
/// Widget ViewModel for Home Grid
/// </summary>
public sealed partial class WidgetViewModel : ObservableObject
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Icon { get; set; } = "";
    public string IconColor { get; set; } = "#FFFFFF";
    public string Description { get; set; } = "";
    public IRelayCommand? LaunchCommand { get; set; }

    // Live Data
    [ObservableProperty]
    private bool _hasLiveValue = false;

    [ObservableProperty]
    private string _liveValue = "";

    [ObservableProperty]
    private string _liveUnit = "";

    [ObservableProperty]
    private string _liveValueColor = "#FFFFFF";

    // Status Badge
    [ObservableProperty]
    private bool _hasStatus = false;

    [ObservableProperty]
    private string _statusText = "";

    [ObservableProperty]
    private string _statusColor = "#757575";
}