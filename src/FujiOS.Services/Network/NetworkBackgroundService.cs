namespace FujiOS.Services.Network;

using FujiOS.Core.Interfaces;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

/// <summary>
/// Network Management Background Service
/// Handles: WiFi, Ethernet, Cellular, Hotspot, connectivity monitoring
/// </summary>
public sealed class NetworkBackgroundService : BackgroundService
{
    private readonly ILogger<NetworkBackgroundService> _logger;
    private readonly INetworkService _network;
    private readonly NetworkOptions _options;
    private NetworkIpcServer? _ipcServer;

    public NetworkBackgroundService(
        ILogger<NetworkBackgroundService> logger,
        INetworkService network,
        IOptions<NetworkOptions> options)
    {
        _logger = logger;
        _network = network;
        _options = options.Value;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Network Background Service starting...");

        _network.StatusChanged += OnStatusChanged;

        if (_options.EnableIpc)
        {
            _ipcServer = new NetworkIpcServer(_network, _logger);
            await _ipcServer.StartAsync(_options.IpcPipeName, stoppingToken);
        }

        // Periodic connectivity check
        var timer = new PeriodicTimer(TimeSpan.FromSeconds(30));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            var status = _network.CurrentStatus;
            _logger.LogDebug("Network: {Connected}, {Type}, {Signal}%, {Ssid}",
                status.IsConnected, status.PrimaryType, status.SignalStrength * 100, status.Ssid ?? "N/A");
        }
    }

    private void OnStatusChanged(NetworkStatus status)
    {
        _logger.LogInformation("Network Status: {Connected} via {Type} ({Interface}), Signal: {Signal}%",
            status.IsConnected, status.PrimaryType, status.PrimaryInterface, status.SignalStrength * 100);
        _ipcServer?.BroadcastStatus(status);
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Network Background Service stopping...");
        _network.StatusChanged -= OnStatusChanged;
        _ipcServer?.Dispose();
        await base.StopAsync(cancellationToken);
    }
}

public class NetworkOptions
{
    public bool EnableIpc { get; set; } = true;
    public string IpcPipeName { get; set; } = "fuji-os-network";
    public string? PreferredWifiSsid { get; set; }
    public string? PreferredWifiPassword { get; set; }
    public bool AutoHotspot { get; set; } = true;
    public string HotspotSsid { get; set; } = "FujiOS";
    public string HotspotPassword { get; set; } = "fuji1234";
    public int ConnectivityCheckIntervalSeconds { get; set; } = 30;
    public string ConnectivityTestUrl { get; set; } = "http://www.msftconnecttest.com/connecttest.txt";
}

// Network IPC
public sealed class NetworkIpcServer : IDisposable
{
    private readonly INetworkService _network;
    private readonly ILogger _logger;
    private NamedPipeServerStream? _server;
    private readonly CancellationTokenSource _cts = new();
    private readonly List<StreamWriter> _clients = new();
    private readonly object _lock = new();

    public NetworkIpcServer(INetworkService network, ILogger logger)
    {
        _network = network;
        _logger = logger;
    }

    public async Task StartAsync(string pipeName, CancellationToken ct)
    {
        _server = new NamedPipeServerStream(pipeName, PipeDirection.InOut, 5,
            PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
        _ = AcceptAsync(ct);
        _logger.LogInformation("Network IPC server started: {Pipe}", pipeName);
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
            type = "status",
            data = _network.CurrentStatus
        }));
    }

    public void BroadcastStatus(NetworkStatus status)
    {
        var json = JsonSerializer.Serialize(new { type = "status", data = status });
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