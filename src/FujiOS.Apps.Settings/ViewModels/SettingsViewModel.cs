namespace FujiOS.Apps.Settings.ViewModels;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FujiOS.Core.Interfaces;
using Microsoft.Extensions.Logging;
using System.Diagnostics;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;

/// <summary>
/// Settings ViewModel - System Configuration with In-App Update
/// </summary>
public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly ILogger<SettingsViewModel> _logger;
    private readonly ISettingsStore _settings;
    private readonly ICanBusService _canBus;
    private readonly IPowerService _power;
    private readonly INetworkService _network;

    // Update IPC
    private const string UpdatePipeName = "fuji-os-update";
    private NamedPipeClientStream? _updatePipe;
    private StreamReader? _pipeReader;
    private StreamWriter? _pipeWriter;
    private CancellationTokenSource? _pipeCts;
    private Task? _pipeListenerTask;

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
        _ = ConnectUpdatePipeAsync();
    }

    // ========== Display ==========
    [ObservableProperty] private bool _nightMode = true;
    [ObservableProperty] private double _brightness = 0.8;
    [ObservableProperty] private bool _showGuidelines = true;

    // ========== Connectivity ==========
    [ObservableProperty] private bool _wifiEnabled = true;
    [ObservableProperty] private string _wifiStatus = "Disconnected";
    [ObservableProperty] private bool _bluetoothEnabled = true;
    [ObservableProperty] private string _bluetoothStatus = "Disconnected";

    // ========== CAN Bus ==========
    [ObservableProperty] private bool _canBusEnabled = true;
    [ObservableProperty] private string _canBusStatus = "Disconnected";
    [ObservableProperty] private string _bleDeviceName = "E37";

    // ========== Power ==========
    [ObservableProperty] private double _batteryPercent = 1.0;
    [ObservableProperty] private bool _isIgnitionOn = false;
    [ObservableProperty] private string _ignitionStatus = "OFF";
    [ObservableProperty] private int _shutdownDelayMinutes = 5;

    // ========== System / Update ==========
    [ObservableProperty] private string _appVersion = "1.0.0";

    // Update State
    [ObservableProperty] private bool _updateAvailable = false;
    [ObservableProperty] private bool _updateDownloaded = false;
    [ObservableProperty] private bool _isChecking = false;
    [ObservableProperty] private bool _isDownloading = false;
    [ObservableProperty] private bool _isInstalling = false;
    [ObservableProperty] private int _downloadProgress = 0;
    [ObservableProperty] private string _updateStatusText = "";
    [ObservableProperty] private string _updateDetailText = "";
    [ObservableProperty] private UpdateManifest? _updateManifest;

    // Computed Properties
    public bool IsNotUpdating => !_isChecking && !_isDownloading && !_isInstalling;
    public bool UpdateAvailableAndNotDownloading => _updateAvailable && !_updateDownloaded && !_isDownloading;
    public bool UpdateDownloadedAndNotInstalling => _updateDownloaded && !_isInstalling;
    public bool IsUpdatingOrDownloading => _isChecking || _isDownloading || _isInstalling;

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

    // ========== IPC Connection to Update Service ==========
    private async Task ConnectUpdatePipeAsync()
    {
        while (true)
        {
            try
            {
                _updatePipe = new NamedPipeClientStream(".", UpdatePipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
                await _updatePipe.ConnectAsync(5000);

                _pipeReader = new StreamReader(_updatePipe, Encoding.UTF8, leaveOpen: true);
                _pipeWriter = new StreamWriter(_updatePipe, Encoding.UTF8, leaveOpen: true) { AutoFlush = true };

                _pipeCts = new CancellationTokenSource();
                _pipeListenerTask = ListenForBroadcastsAsync(_pipeCts.Token);

                _logger.LogInformation("Connected to Update Service IPC");
                return;
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Update Service not available, retrying in 10s...");
                await Task.Delay(10000);
            }
        }
    }

    private async Task ListenForBroadcastsAsync(CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested && _pipeReader != null)
            {
                var line = await _pipeReader.ReadLineAsync();
                if (line == null) break;

                var broadcast = JsonSerializer.Deserialize<UpdateBroadcast>(line);
                if (broadcast != null)
                {
                    HandleBroadcast(broadcast);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Update IPC listener stopped");
            // Reconnect
            _ = ConnectUpdatePipeAsync();
        }
    }

    private void HandleBroadcast(UpdateBroadcast broadcast)
    {
        switch (broadcast.Type)
        {
            case "update_available":
                if (broadcast.Manifest != null)
                {
                    UpdateManifest = broadcast.Manifest;
                    UpdateAvailable = true;
                    UpdateDownloaded = false;
                    DownloadProgress = 0;
                    UpdateStatusText = "พบอัพเดทใหม่";
                    UpdateDetailText = $"Version {broadcast.Manifest.Version} พร้อมดาวน์โหลด";
                }
                break;

            case "download_progress":
                IsDownloading = true;
                DownloadProgress = broadcast.Percent;
                UpdateStatusText = "กำลังดาวน์โหลด";
                UpdateDetailText = broadcast.Message;
                break;

            case "install_complete":
                IsDownloading = false;
                IsInstalling = false;
                if (broadcast.Success)
                {
                    UpdateDownloaded = true;
                    UpdateStatusText = "ดาวน์โหลดเสร็จสิ้น";
                    UpdateDetailText = "กด Install เพื่อติดตั้ง (จะต้อง Restart)";
                }
                else
                {
                    UpdateStatusText = "ดาวน์โหลดล้มเหลว";
                    UpdateDetailText = broadcast.Message;
                }
                break;

            case "checking":
                IsChecking = true;
                UpdateStatusText = "กำลังตรวจสอบ...";
                UpdateDetailText = "";
                break;

            case "check_complete":
                IsChecking = false;
                if (!broadcast.Success)
                {
                    UpdateStatusText = "ไม่พบอัพเดท";
                    UpdateDetailText = broadcast.Message;
                }
                break;
        }
    }

    private async Task SendCommandAsync(UpdateCommand cmd)
    {
        if (_pipeWriter == null)
        {
            await ConnectUpdatePipeAsync();
        }

        if (_pipeWriter != null)
        {
            var json = JsonSerializer.Serialize(cmd);
            await _pipeWriter.WriteLineAsync(json);
        }
    }

    // ========== Event Handlers ==========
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

    // ========== Commands ==========
    [RelayCommand]
    private async Task WifiSettingsAsync() => _logger.LogInformation("Open WiFi settings");

    [RelayCommand]
    private async Task BluetoothSettingsAsync() => _logger.LogInformation("Open Bluetooth settings");

    [RelayCommand]
    private async Task ScanBleAsync()
    {
        _logger.LogInformation("Scanning for BLE devices...");
        CanBusStatus = "Scanning...";
        await Task.Delay(5000);
        CanBusStatus = _canBus.State.ToString();
    }

    [RelayCommand]
    private async Task ViewCanLogAsync() => _logger.LogInformation("View CAN log");

    [RelayCommand]
    private async Task CheckUpdatesAsync()
    {
        if (IsChecking) return;

        IsChecking = true;
        UpdateStatusText = "กำลังตรวจสอบอัพเดท...";
        UpdateDetailText = "";
        UpdateAvailable = false;
        UpdateManifest = null;

        await SendCommandAsync(new UpdateCommand { Id = Guid.NewGuid().ToString(), Action = "check" });

        // Timeout fallback
        _ = Task.Run(async () =>
        {
            await Task.Delay(30000);
            if (IsChecking)
            {
                IsChecking = false;
                UpdateStatusText = "หมดเวลา (Timeout)";
                UpdateDetailText = "Update Service ไม่ตอบสนอง";
            }
        });
    }

    [RelayCommand]
    private async Task DownloadUpdateAsync()
    {
        if (_updateManifest == null || IsDownloading) return;

        IsDownloading = true;
        DownloadProgress = 0;
        UpdateStatusText = "เริ่มดาวน์โหลด...";
        UpdateDetailText = $"Version {_updateManifest.Version} ({_updateManifest.PackageSizeBytes / 1024 / 1024} MB)";

        await SendCommandAsync(new UpdateCommand
        {
            Id = Guid.NewGuid().ToString(),
            Action = "download",
            Manifest = _updateManifest
        });
    }

    [RelayCommand]
    private async Task InstallUpdateAsync()
    {
        if (!UpdateDownloaded || IsInstalling) return;

        var confirmed = await ShowConfirmDialogAsync(
            "ติดตั้งอัพเดท",
            "การติดตั้งจะทำให้เครื่อง Restart อัตโนมัติ ต้องการดำเนินการต่อหรือไม่?");

        if (!confirmed) return;

        IsInstalling = true;
        UpdateStatusText = "กำลังติดตั้ง...";
        UpdateDetailText = "กรุณารอสักครู่ เครื่องจะ Restart อัตโนมัติ";

        // Trigger install via Update Service (which runs as Admin)
        await SendCommandAsync(new UpdateCommand
        {
            Id = Guid.NewGuid().ToString(),
            Action = "install",
            Manifest = _updateManifest
        });

        // Fallback: Direct install if service not responding
        _ = Task.Run(async () =>
        {
            await Task.Delay(10000);
            if (IsInstalling)
            {
                await InstallMsixDirectAsync();
            }
        });
    }

    private async Task<bool> ShowConfirmDialogAsync(string title, string message)
    {
        // In real app, use ContentDialog
        // For now, return true (or implement proper dialog)
        return true;
    }

    private async Task InstallMsixDirectAsync()
    {
        try
        {
            // Find downloaded package in temp
            var tempPath = Path.Combine(Path.GetTempPath(), $"FujiOS_{_updateManifest?.Version}.msix");
            if (File.Exists(tempPath))
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = $"-Command \"Add-AppxPackage -Path '{tempPath}' -ForceApplicationShutdown\"",
                    Verb = "runas",
                    UseShellExecute = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                };
                Process.Start(psi);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Direct install failed");
        }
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

    // ========== Settings Persistence ==========
    partial void OnNightModeChanged(bool value) => _settings.Set("NightMode", value);
    partial void OnBrightnessChanged(double value) => _settings.Set("Brightness", value);
    partial void OnShowGuidelinesChanged(bool value) => _settings.Set("ShowGuidelines", value);
    partial void OnWifiEnabledChanged(bool value) => _settings.Set("WifiEnabled", value);
    partial void OnBluetoothEnabledChanged(bool value) => _settings.Set("BluetoothEnabled", value);
    partial void OnCanBusEnabledChanged(bool value) => _settings.Set("CanBusEnabled", value);
    partial void OnBleDeviceNameChanged(string value) => _settings.Set("BleDeviceName", value);
    partial void OnShutdownDelayMinutesChanged(int value) => _settings.Set("ShutdownDelayMinutes", value);
}

// ========== IPC Message Types ==========
public record UpdateBroadcast(
    string Type,
    bool Success = true,
    string? Message = null,
    int Percent = 0,
    UpdateManifest? Manifest = null
);

public record UpdateCommand(
    string Id,
    string Action, // "check", "download", "install"
    UpdateManifest? Manifest = null
);

public record UpdateManifest(
    string Version,
    string PackageUrl,
    long PackageSizeBytes,
    string ReleaseNotes,
    string MinOsVersion,
    string[] RequiredCapabilities,
    DateTime ReleaseDate,
    string Signature
);