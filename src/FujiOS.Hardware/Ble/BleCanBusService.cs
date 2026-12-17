namespace FujiOS.Hardware.Ble;

using System.Buffers.Binary;
using System.Diagnostics;
using FujiOS.Core.Interfaces;
using FujiOS.Core.Models;
using FujiOS.Hardware.Can;
using Microsoft.Extensions.Logging;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Devices.Enumeration;

/// <summary>
/// BLE CAN Bus Service for Bobcat E37 Monitor (and similar BLE-to-CAN adapters)
/// Supports Nordic UART Service (NUS) and custom CAN-over-BLE protocols
/// </summary>
public sealed class BleCanBusService : ICanBusService, IAsyncDisposable
{
    private readonly ILogger<BleCanBusService> _logger;
    private readonly BleCanOptions _options;

    private BluetoothLEDevice? _device;
    private GattDeviceService? _service;
    private GattCharacteristic? _txCharacteristic;  // Notify (device -> app)
    private GattCharacteristic? _rxCharacteristic;  // Write (app -> device)
    private CancellationTokenSource? _reconnectCts;
    private Task? _reconnectTask;
    private readonly object _stateLock = new();

    // Signal cache
    private readonly ConcurrentDictionary<(uint Pgn, uint Spn), J1939Signal> _signalCache = new();
    private readonly J1939Parser _parser = new();

    // Events
    public event Action<CanFrame>? FrameReceived;
    public event Action<J1939Signal>? SignalUpdated;

    public ConnectionState State { get; private set; } = ConnectionState.Disconnected;
    public string DeviceId => _options.DeviceName ?? "BLE_CAN";

    public BleCanBusService(ILogger<BleCanBusService> logger, BleCanOptions? options = null)
    {
        _logger = logger;
        _options = options ?? new BleCanOptions();
    }

    /// <summary>
    /// Scan for and connect to the BLE CAN adapter
    /// </summary>
    public async Task<bool> StartAsync(CancellationToken ct = default)
    {
        if (State == ConnectionState.Connected) return true;

        SetState(ConnectionState.Connecting);
        _logger.LogInformation("Starting BLE CAN service, scanning for device: {DeviceName}", _options.DeviceName);

        try
        {
            var device = await FindDeviceAsync(ct);
            if (device == null)
            {
                _logger.LogError("BLE CAN device not found: {DeviceName}", _options.DeviceName);
                SetState(ConnectionState.Error);
                return false;
            }

            var connected = await ConnectToDeviceAsync(device, ct);
            if (!connected)
            {
                SetState(ConnectionState.Error);
                return false;
            }

            // Start auto-reconnect monitor
            _reconnectCts = new CancellationTokenSource();
            _reconnectTask = MonitorConnectionAsync(_reconnectCts.Token);

            SetState(ConnectionState.Connected);
            _logger.LogInformation("BLE CAN service connected successfully");
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to start BLE CAN service");
            SetState(ConnectionState.Error);
            return false;
        }
    }

    private async Task<BluetoothLEDevice?> FindDeviceAsync(CancellationToken ct)
    {
        // Try paired devices first
        var selector = BluetoothLEDevice.GetDeviceSelectorFromPairingState(false);
        var devices = await DeviceInformation.FindAllAsync(selector);

        foreach (var info in devices)
        {
            if (MatchesDeviceFilter(info.Name))
            {
                _logger.LogDebug("Found paired device: {Name} ({Id})", info.Name, info.Id);
                return await BluetoothLEDevice.FromIdAsync(info.Id);
            }
        }

        // Scan for unpaired devices
        _logger.LogDebug("Scanning for unpaired BLE devices...");
        var watcher = DeviceInformation.CreateWatcher(
            BluetoothLEDevice.GetDeviceSelector(),
            new[] { "System.Devices.Aep.Bluetooth.Le.IsConnectable" });

        var tcs = new TaskCompletionSource<BluetoothLEDevice?>();
        var foundDevices = new List<DeviceInformation>();

        watcher.Added += async (sender, args) =>
        {
            if (MatchesDeviceFilter(args.Name))
            {
                foundDevices.Add(args);
                watcher.Stop();
                var dev = await BluetoothLEDevice.FromIdAsync(args.Id);
                tcs.TrySetResult(dev);
            }
        };

        watcher.Start();
        using (ct.Register(() => { watcher.Stop(); tcs.TrySetCanceled(ct); }))
        {
            var device = await tcs.Task;
            return device;
        }
    }

    private bool MatchesDeviceFilter(string? name)
    {
        if (string.IsNullOrEmpty(name)) return false;
        if (!string.IsNullOrEmpty(_options.DeviceName) &&
            name.Contains(_options.DeviceName, StringComparison.OrdinalIgnoreCase))
            return true;
        if (!string.IsNullOrEmpty(_options.DeviceNamePrefix) &&
            name.StartsWith(_options.DeviceNamePrefix, StringComparison.OrdinalIgnoreCase))
            return true;
        return false;
    }

    private async Task<bool> ConnectToDeviceAsync(BluetoothLEDevice device, CancellationToken ct)
    {
        _device = device;
        _device.ConnectionStatusChanged += OnConnectionStatusChanged;

        // Get services
        var serviceResult = await _device.GetGattServicesAsync(BluetoothCacheMode.Uncached);
        if (serviceResult.Status != GattCommunicationStatus.Success)
        {
            _logger.LogError("Failed to get GATT services: {Status}", serviceResult.Status);
            return false;
        }

        // Find service (try NUS first, then custom)
        _service = serviceResult.Services.FirstOrDefault(s =>
            s.Uuid == BleUuids.NordicUartService ||
            (_options.CustomServiceUuid != Guid.Empty && s.Uuid == _options.CustomServiceUuid));

        if (_service == null)
        {
            _logger.LogError("CAN service not found. Available services: {Services}",
                string.Join(", ", serviceResult.Services.Select(s => s.Uuid.ToString())));
            return false;
        }

        _logger.LogInformation("Using service: {ServiceUuid}", _service.Uuid);

        // Get characteristics
        var charResult = await _service.GetCharacteristicsAsync(BluetoothCacheMode.Uncached);
        if (charResult.Status != GattCommunicationStatus.Success)
        {
            _logger.LogError("Failed to get characteristics: {Status}", charResult.Status);
            return false;
        }

        // TX = Notify (device sends data)
        _txCharacteristic = charResult.Characteristics.FirstOrDefault(c =>
            c.Uuid == BleUuids.NordicUartTx ||
            c.CharacteristicProperties.HasFlag(GattCharacteristicProperties.Notify));

        // RX = Write (app sends commands)
        _rxCharacteristic = charResult.Characteristics.FirstOrDefault(c =>
            c.Uuid == BleUuids.NordicUartRx ||
            c.CharacteristicProperties.HasFlag(GattCharacteristicProperties.Write) ||
            c.CharacteristicProperties.HasFlag(GattCharacteristicProperties.WriteWithoutResponse));

        if (_txCharacteristic == null)
        {
            _logger.LogError("TX characteristic (Notify) not found");
            return false;
        }

        // Subscribe to notifications
        var cccdResult = await _txCharacteristic.WriteClientCharacteristicConfigurationDescriptorAsync(
            GattClientCharacteristicConfigurationDescriptorValue.Notify);

        if (cccdResult != GattCommunicationStatus.Success)
        {
            _logger.LogError("Failed to enable notifications: {Status}", cccdResult);
            return false;
        }

        _txCharacteristic.ValueChanged += OnValueChanged;
        _logger.LogInformation("BLE CAN notifications enabled");

        // Send init command if configured
        if (!string.IsNullOrEmpty(_options.InitCommand))
        {
            await SendCommandAsync(_options.InitCommand);
        }

        return true;
    }

    private void OnConnectionStatusChanged(BluetoothLEDevice sender, object args)
    {
        _logger.LogWarning("BLE connection status changed: {Status}", sender.ConnectionStatus);
        if (sender.ConnectionStatus == BluetoothConnectionStatus.Disconnected)
        {
            SetState(ConnectionState.Reconnecting);
        }
    }

    private void OnValueChanged(GattCharacteristic sender, GattValueChangedEventArgs args)
    {
        try
        {
            var data = new byte[args.CharacteristicValue.Length];
            using var reader = Windows.Storage.Streams.DataReader.FromBuffer(args.CharacteristicValue);
            reader.ReadBytes(data);

            ParseAndEmitFrames(data);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing BLE notification");
        }
    }

    private void ParseAndEmitFrames(byte[] payload)
    {
        // Try multiple frame formats
        var frames = _options.FrameFormat switch
        {
            BleFrameFormat.NordicUartCan => ParseNordicUartCan(payload),
            BleFrameFormat.RawCan => ParseRawCan(payload),
            BleFrameFormat.JsonText => ParseJsonText(payload),
            _ => ParseAutoDetect(payload)
        };

        foreach (var frame in frames)
        {
            FrameReceived?.Invoke(frame);

            // Parse J1939 signals
            var signals = _parser.Parse(frame);
            foreach (var signal in signals)
            {
                _signalCache[(signal.Pgn, signal.Spn)] = signal;
                SignalUpdated?.Invoke(signal);
            }
        }
    }

    // Frame parsers for different BLE-to-CAN adapter formats
    private IEnumerable<CanFrame> ParseNordicUartCan(byte[] data)
    {
        // Format: [CAN_ID:4][DLC:1][DATA:N] repeated
        int offset = 0;
        while (offset + 5 <= data.Length)
        {
            uint canId = BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(offset));
            byte dlc = data[offset + 4];
            if (offset + 5 + dlc > data.Length) break;

            byte[] frameData = data.AsSpan(offset + 5, dlc).ToArray();
            yield return new CanFrame(canId, frameData);
            offset += 5 + dlc;
        }
    }

    private IEnumerable<CanFrame> ParseRawCan(byte[] data)
    {
        // Assume entire payload is one CAN frame: [ID:4][DLC:1][DATA:8]
        if (data.Length >= 5)
        {
            uint canId = BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(0, 4));
            byte dlc = Math.Min(data[4], (byte)8);
            byte[] frameData = data.AsSpan(5, Math.Min(dlc, data.Length - 5)).ToArray();
            yield return new CanFrame(canId, frameData);
        }
    }

    private IEnumerable<CanFrame> ParseJsonText(byte[] data)
    {
        // Try to parse as JSON: {"id":123,"data":[1,2,3]}
        try
        {
            var json = System.Text.Encoding.UTF8.GetString(data);
            // Simple JSON parsing - in production use System.Text.Json
            _logger.LogDebug("Received JSON: {Json}", json);
        }
        catch { }
        yield break;
    }

    private IEnumerable<CanFrame> ParseAutoDetect(byte[] data)
    {
        // Try Nordic UART CAN first (most common)
        var frames = ParseNordicUartCan(data).ToList();
        if (frames.Count > 0) return frames;

        // Try raw single frame
        frames = ParseRawCan(data).ToList();
        if (frames.Count > 0) return frames;

        _logger.LogWarning("Unknown frame format, {Length} bytes: {Hex}", data.Length, BitConverter.ToString(data));
        return Enumerable.Empty<CanFrame>();
    }

    public async Task<bool> SendAsync(CanFrame frame, CancellationToken ct = default)
    {
        if (_rxCharacteristic == null || State != ConnectionState.Connected) return false;

        try
        {
            // Format: [CAN_ID:4][DLC:1][DATA:N]
            var buffer = new byte[5 + frame.Data.Length];
            BinaryPrimitives.WriteUInt32BigEndian(buffer.AsSpan(0, 4), frame.CanId);
            buffer[4] = (byte)frame.Data.Length;
            frame.Data.CopyTo(buffer.AsSpan(5));

            using var writer = new Windows.Storage.Streams.DataWriter();
            writer.WriteBytes(buffer);
            var result = await _rxCharacteristic.WriteValueAsync(writer.DetachBuffer(), GattWriteOption.WriteWithoutResponse);
            return result == GattCommunicationStatus.Success;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send CAN frame");
            return false;
        }
    }

    private async Task<bool> SendCommandAsync(string command)
    {
        if (_rxCharacteristic == null) return false;
        try
        {
            var data = System.Text.Encoding.UTF8.GetBytes(command);
            using var writer = new Windows.Storage.Streams.DataWriter();
            writer.WriteBytes(data);
            var result = await _rxCharacteristic.WriteValueAsync(writer.DetachBuffer());
            return result == GattCommunicationStatus.Success;
        }
        catch { return false; }
    }

    public J1939Signal? GetLatestSignal(uint pgn, uint spn) =>
        _signalCache.TryGetValue((pgn, spn), out var signal) ? signal : null;

    public IReadOnlyDictionary<(uint Pgn, uint Spn), J1939Signal> GetAllSignals() =>
        _signalCache.ToDictionary(kvp => kvp.Key, kvp => kvp.Value);

    public async Task StopAsync(CancellationToken ct = default)
    {
        _logger.LogInformation("Stopping BLE CAN service");
        SetState(ConnectionState.Disconnected);

        _reconnectCts?.Cancel();
        if (_reconnectTask != null)
        {
            try { await _reconnectTask; } catch { }
        }

        if (_txCharacteristic != null)
        {
            _txCharacteristic.ValueChanged -= OnValueChanged;
            try { await _txCharacteristic.WriteClientCharacteristicConfigurationDescriptorAsync(GattClientCharacteristicConfigurationDescriptorValue.None); } catch { }
        }

        _device?.Dispose();
        _device = null;
        _service = null;
        _txCharacteristic = null;
        _rxCharacteristic = null;
    }

    private async Task MonitorConnectionAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            await Task.Delay(TimeSpan.FromSeconds(5), ct);

            if (_device?.ConnectionStatus == BluetoothConnectionStatus.Disconnected && State != ConnectionState.Disconnected)
            {
                _logger.LogWarning("BLE disconnected, attempting reconnect...");
                SetState(ConnectionState.Reconnecting);

                var success = await ReconnectAsync(ct);
                if (!success)
                {
                    await Task.Delay(TimeSpan.FromSeconds(_options.ReconnectIntervalSeconds), ct);
                }
            }
        }
    }

    private async Task<bool> ReconnectAsync(CancellationToken ct)
    {
        try
        {
            // Clean up old
            if (_txCharacteristic != null)
            {
                _txCharacteristic.ValueChanged -= OnValueChanged;
            }
            _device?.Dispose();

            // Find and reconnect
            var device = await FindDeviceAsync(ct);
            if (device == null) return false;

            return await ConnectToDeviceAsync(device, ct);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Reconnect failed");
            return false;
        }
    }

    private void SetState(ConnectionState newState)
    {
        lock (_stateLock)
        {
            if (State != newState)
            {
                var old = State;
                State = newState;
                _logger.LogInformation("BLE CAN state: {Old} -> {New}", old, newState);
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync();
        _reconnectCts?.Dispose();
    }
}

/// <summary>
/// Configuration options for BLE CAN service
/// </summary>
public class BleCanOptions
{
    public string? DeviceName { get; set; } = "E37";
    public string? DeviceNamePrefix { get; set; } = "CAN";
    public Guid CustomServiceUuid { get; set; } = Guid.Empty;
    public BleFrameFormat FrameFormat { get; set; } = BleFrameFormat.AutoDetect;
    public string? InitCommand { get; set; } = "AT\r\n";  // Common ELM327 init
    public int ReconnectIntervalSeconds { get; set; } = 10;
    public int FrameTimeoutMs { get; set; } = 1000;
}

public enum BleFrameFormat
{
    AutoDetect,
    NordicUartCan,
    RawCan,
    JsonText
}

internal static class BleUuids
{
    // Nordic UART Service (commonly used for BLE-to-CAN bridges)
    public static readonly Guid NordicUartService = Guid.Parse("6E400001-B5A3-F393-E0A9-E50E24DCCA9E");
    public static readonly Guid NordicUartTx = Guid.Parse("6E400003-B5A3-F393-E0A9-E50E24DCCA9E");  // Notify
    public static readonly Guid NordicUartRx = Guid.Parse("6E400002-B5A3-F393-E0A9-E50E24DCCA9E");  // Write
}