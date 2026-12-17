namespace FujiOS.Services.Gps;

using FujiOS.Core.Interfaces;
using FujiOS.Hardware.Serial;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

/// <summary>
/// GPS Background Service - reads NMEA from Serial/USB, exposes via IPC
/// </summary>
public sealed class GpsBackgroundService : BackgroundService
{
    private readonly ILogger<GpsBackgroundService> _logger;
    private readonly IGpsService _gps;
    private readonly GpsOptions _options;
    private GpsIpcServer? _ipcServer;

    public GpsBackgroundService(
        ILogger<GpsBackgroundService> logger,
        IGpsService gps,
        IOptions<GpsOptions> options)
    {
        _logger = logger;
        _gps = gps;
        _options = options.Value;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("GPS Background Service starting...");

        _gps.FixReceived += OnFixReceived;
        _gps.StatusChanged += OnStatusChanged;

        var started = await _gps.StartAsync(stoppingToken);
        if (!started)
        {
            _logger.LogWarning("GPS hardware not started, will retry");
            await RetryStartAsync(stoppingToken);
        }

        if (_options.EnableIpc)
        {
            _ipcServer = new GpsIpcServer(_gps, _logger);
            await _ipcServer.StartAsync(_options.IpcPipeName, stoppingToken);
        }

        // Periodic status log
        var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            var fix = _gps.LatestFix;
            if (fix.HasValue)
            {
                _logger.LogDebug("GPS: {Lat:F6}, {Lon:F6}, {Speed:F1} km/h, {Sats} sats, HDOP={Hdop:F1}",
                    fix.Value.Latitude, fix.Value.Longitude, fix.Value.SpeedKmh,
                    fix.Value.Satellites, fix.Value.Hdop);
            }
        }
    }

    private void OnFixReceived(GpsFix fix)
    {
        _ipcServer?.BroadcastFix(fix);
    }

    private void OnStatusChanged(GpsStatus status)
    {
        _logger.LogInformation("GPS Status: {Status}", status.IsActive ? "Active" : "Inactive");
        _ipcServer?.BroadcastStatus(status);
    }

    private async Task RetryStartAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            await Task.Delay(TimeSpan.FromSeconds(30), ct);
            if (await _gps.StartAsync(ct))
            {
                _logger.LogInformation("GPS hardware reconnected");
                break;
            }
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("GPS Background Service stopping...");
        _gps.FixReceived -= OnFixReceived;
        _gps.StatusChanged -= OnStatusChanged;

        _ipcServer?.Dispose();
        await _gps.StopAsync(cancellationToken);
        await base.StopAsync(cancellationToken);
    }
}

public class GpsOptions
{
    public string PortName { get; set; } = "COM3";
    public int BaudRate { get; set; } = 9600;
    public bool EnableIpc { get; set; } = true;
    public string IpcPipeName { get; set; } = "fuji-os-gps";
    public bool AutoReconnect { get; set; } = true;
    public int MinSatellites { get; set; } = 4;
    public double MaxHdop { get; set; } = 2.5;
}

// Simple IPC server for GPS
public sealed class GpsIpcServer : IDisposable
{
    private readonly IGpsService _gps;
    private readonly ILogger _logger;
    private NamedPipeServerStream? _server;
    private Task? _acceptTask;
    private readonly CancellationTokenSource _cts = new();
    private readonly List<StreamWriter> _clients = new();
    private readonly object _lock = new();

    public GpsIpcServer(IGpsService gps, ILogger logger)
    {
        _gps = gps;
        _logger = logger;
    }

    public async Task StartAsync(string pipeName, CancellationToken ct)
    {
        _server = new NamedPipeServerStream(pipeName, PipeDirection.InOut, 5,
            PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
        _acceptTask = AcceptAsync(ct);
        _logger.LogInformation("GPS IPC server started: {Pipe}", pipeName);
    }

    private async Task AcceptAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await _server!.WaitForConnectionAsync(ct);
                _ = HandleClientAsync(_server, ct);
            }
            catch (OperationCanceledException) { break; }
            catch { }
        }
    }

    private async Task HandleClientAsync(NamedPipeServerStream server, CancellationToken ct)
    {
        var writer = new StreamWriter(server) { AutoFlush = true };
        lock (_lock) _clients.Add(writer);

        try
        {
            // Send current fix
            if (_gps.LatestFix is GpsFix fix)
                await writer.WriteLineAsync(JsonSerializer.Serialize(new { type = "fix", data = fix }));

            // Keep alive
            while (!ct.IsCancellationRequested && server.IsConnected)
                await Task.Delay(1000, ct);
        }
        finally
        {
            lock (_lock) _clients.Remove(writer);
        }
    }

    public void BroadcastFix(GpsFix fix)
    {
        var json = JsonSerializer.Serialize(new { type = "fix", data = fix });
        Broadcast(json);
    }

    public void BroadcastStatus(GpsStatus status)
    {
        var json = JsonSerializer.Serialize(new { type = "status", data = status });
        Broadcast(json);
    }

    private void Broadcast(string json)
    {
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

    public void Dispose()
    {
        _cts.Cancel();
        _server?.Dispose();
    }
}