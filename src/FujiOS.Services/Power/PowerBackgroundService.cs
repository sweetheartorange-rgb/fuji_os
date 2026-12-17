namespace FujiOS.Services.Power;

using FujiOS.Core.Interfaces;
using FujiOS.Hardware.Gpio;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

/// <summary>
/// Power/Ignition Management Background Service
/// Handles: Ignition sense, graceful shutdown, sleep/wake, battery monitoring
/// </summary>
public sealed class PowerBackgroundService : BackgroundService
{
    private readonly ILogger<PowerBackgroundService> _logger;
    private readonly IPowerService _power;
    private readonly PowerOptions _options;
    private PowerIpcServer? _ipcServer;
    private DateTime? _ignitionOffTime;
    private bool _shutdownRequested;

    public PowerBackgroundService(
        ILogger<PowerBackgroundService> logger,
        IPowerService power,
        IOptions<PowerOptions> options)
    {
        _logger = logger;
        _power = power;
        _options = options.Value;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Power Background Service starting...");

        _power.IgnitionChanged += OnIgnitionChanged;
        _power.PowerEvent += OnPowerEvent;

        if (_options.EnableIpc)
        {
            _ipcServer = new PowerIpcServer(_power, _logger);
            await _ipcServer.StartAsync(_options.IpcPipeName, stoppingToken);
        }

        // Monitor loop
        var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await CheckPowerStateAsync(stoppingToken);
        }
    }

    private void OnIgnitionChanged(bool isOn)
    {
        _logger.LogInformation("Ignition: {State}", isOn ? "ON" : "OFF");
        _ignitionOffTime = isOn ? null : DateTime.UtcNow;
        _shutdownRequested = false;
        _ipcServer?.BroadcastIgnition(isOn);
    }

    private void OnPowerEvent(PowerEvent evt)
    {
        _logger.LogInformation("Power Event: {Event}", evt);
        _ipcServer?.BroadcastEvent(evt);

        switch (evt)
        {
            case PowerEvent.BatteryCritical:
                _ = RequestEmergencyShutdownAsync("Critical battery");
                break;
            case PowerEvent.ExternalPowerDisconnected:
                if (!_power.IsIgnitionOn)
                    _ = RequestShutdownAsync(TimeSpan.FromMinutes(_options.ShutdownDelayMinutes), "External power lost");
                break;
        }
    }

    private async Task CheckPowerStateAsync(CancellationToken ct)
    {
        // Check for shutdown delay after ignition off
        if (!_power.IsIgnitionOn && _ignitionOffTime.HasValue && !_shutdownRequested)
        {
            var elapsed = DateTime.UtcNow - _ignitionOffTime.Value;
            if (elapsed >= TimeSpan.FromMinutes(_options.ShutdownDelayMinutes))
            {
                await RequestShutdownAsync(TimeSpan.Zero, "Ignition off timeout");
            }
            else if (elapsed >= TimeSpan.FromMinutes(_options.WarningMinutes))
            {
                _ipcServer?.BroadcastWarning($"Shutdown in {_options.ShutdownDelayMinutes - _options.WarningMinutes} minutes");
            }
        }

        // Battery monitoring
        if (_power.BatteryPercent > 0 && _power.BatteryPercent <= _options.CriticalBatteryPercent)
        {
            await RequestEmergencyShutdownAsync($"Battery critical: {_power.BatteryPercent}%");
        }
    }

    private async Task RequestShutdownAsync(TimeSpan delay, string reason)
    {
        if (_shutdownRequested) return;
        _shutdownRequested = true;

        _logger.LogWarning("Shutdown requested: {Reason}, delay: {Delay}", reason, delay);
        _ipcServer?.BroadcastShutdownRequest(delay, reason);

        await _power.RequestShutdownAsync(delay, reason);
    }

    private async Task RequestEmergencyShutdownAsync(string reason)
    {
        _logger.LogError("EMERGENCY SHUTDOWN: {Reason}", reason);
        await _power.RequestShutdownAsync(TimeSpan.FromSeconds(10), $"EMERGENCY: {reason}");
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Power Background Service stopping...");
        _power.IgnitionChanged -= OnIgnitionChanged;
        _power.PowerEvent -= OnPowerEvent;
        _ipcServer?.Dispose();
        await base.StopAsync(cancellationToken);
    }
}

public class PowerOptions
{
    public bool EnableIpc { get; set; } = true;
    public string IpcPipeName { get; set; } = "fuji-os-power";
    public int ShutdownDelayMinutes { get; set; } = 5;      // Delay after ignition off
    public int WarningMinutes { get; set; } = 1;            // Warning before shutdown
    public int CriticalBatteryPercent { get; set; } = 5;    // Emergency shutdown %
    public bool HibernateInsteadOfShutdown { get; set; } = false;
    public string? GpioIgnitionPin { get; set; } = "GPIO5"; // For Arduino/ESP32 GPIO
}

// Power IPC
public sealed class PowerIpcServer : IDisposable
{
    private readonly IPowerService _power;
    private readonly ILogger _logger;
    private NamedPipeServerStream? _server;
    private readonly CancellationTokenSource _cts = new();
    private readonly List<StreamWriter> _clients = new();
    private readonly object _lock = new();

    public PowerIpcServer(IPowerService power, ILogger logger)
    {
        _power = power;
        _logger = logger;
    }

    public async Task StartAsync(string pipeName, CancellationToken ct)
    {
        _server = new NamedPipeServerStream(pipeName, PipeDirection.InOut, 5,
            PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
        _ = AcceptAsync(ct);
        _logger.LogInformation("Power IPC server started: {Pipe}", pipeName);
    }

    private async Task AcceptAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await _server!.WaitForConnectionAsync(ct);
                var writer = new StreamWriter(_server) { AutoFlush = true };
                lock (_lock) _clients.Add(writer);
                await SendStateAsync(writer);
                while (!ct.IsCancellationRequested && _server.IsConnected)
                    await Task.Delay(1000, ct);
            }
            catch (OperationCanceledException) { break; }
            catch { }
        }
    }

    private async Task SendStateAsync(StreamWriter writer)
    {
        await writer.WriteLineAsync(JsonSerializer.Serialize(new
        {
            type = "state",
            ignition = _power.IsIgnitionOn,
            externalPower = _power.IsOnExternalPower,
            battery = _power.BatteryPercent,
            eta = _power.EstimatedTimeRemaining?.TotalMinutes
        }));
    }

    public void BroadcastIgnition(bool on) =>
        Broadcast(new { type = "ignition", value = on });

    public void BroadcastEvent(PowerEvent evt) =>
        Broadcast(new { type = "event", value = evt.ToString() });

    public void BroadcastWarning(string msg) =>
        Broadcast(new { type = "warning", message = msg });

    public void BroadcastShutdownRequest(TimeSpan delay, string reason) =>
        Broadcast(new { type = "shutdown_request", delaySeconds = delay.TotalSeconds, reason });

    private void Broadcast(object obj)
    {
        var json = JsonSerializer.Serialize(obj);
        var dead = new List<StreamWriter>();
        lock (_lock)
        {
            foreach (var c in _clients)
            {
                try { c.WriteLine(json); }
                catch { dead.Add(c); }
            }
            foreach (var d in dead) _clients.Remove(d);
        }
    }

    public void Dispose() => _cts.Cancel();
}