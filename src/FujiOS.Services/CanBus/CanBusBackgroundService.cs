namespace FujiOS.Services.CanBus;

using FujiOS.Core.Interfaces;
using FujiOS.Core.Models;
using FujiOS.Hardware.Ble;
using FujiOS.Hardware.Can;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

/// <summary>
/// Background service for CAN Bus - runs as Windows Service or hosted service
/// Exposes CAN data via gRPC/NamedPipe for Shell and Apps
/// </summary>
public sealed class CanBusBackgroundService : BackgroundService
{
    private readonly ILogger<CanBusBackgroundService> _logger;
    private readonly ICanBusService _canBus;
    private readonly J1939Parser _parser;
    private readonly CanBusOptions _options;
    private readonly CanStatistics _stats = new();
    private readonly CancellationTokenSource _shutdownCts = new();

    // IPC Server (gRPC or NamedPipe)
    private CanBusIpcServer? _ipcServer;

    public CanBusBackgroundService(
        ILogger<CanBusBackgroundService> logger,
        ICanBusService canBus,
        J1939Parser parser,
        IOptions<CanBusOptions> options)
    {
        _logger = logger;
        _canBus = canBus;
        _parser = parser;
        _options = options.Value;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("CAN Bus Background Service starting...");

        // Subscribe to events
        _canBus.FrameReceived += OnFrameReceived;
        _canBus.SignalUpdated += OnSignalUpdated;

        // Start CAN hardware
        var started = await _canBus.StartAsync(stoppingToken);
        if (!started)
        {
            _logger.LogError("Failed to start CAN hardware, service will retry");
            await RetryStartAsync(stoppingToken);
        }

        // Start IPC server for Shell/Apps
        if (_options.EnableIpc)
        {
            _ipcServer = new CanBusIpcServer(_canBus, _parser, _logger);
            await _ipcServer.StartAsync(_options.IpcPipeName, stoppingToken);
        }

        // Stats reporting timer
        var statsTimer = new PeriodicTimer(TimeSpan.FromSeconds(30));
        while (await statsTimer.WaitForNextTickAsync(stoppingToken))
        {
            LogStatistics();
        }
    }

    private void OnFrameReceived(CanFrame frame)
    {
        _stats.RecordFrame(frame);
    }

    private void OnSignalUpdated(J1939Signal signal)
    {
        // Broadcast to IPC clients
        _ipcServer?.BroadcastSignal(signal);
    }

    private async Task RetryStartAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            await Task.Delay(TimeSpan.FromSeconds(10), ct);
            if (await _canBus.StartAsync(ct))
            {
                _logger.LogInformation("CAN hardware reconnected successfully");
                break;
            }
        }
    }

    private void LogStatistics()
    {
        var (total, j1939, errors, fps, pgnCounts) = _stats.GetStats();
        _logger.LogInformation("CAN Stats: {Total} frames ({Fps:F1}/s), {J1939} J1939, {Errors} errors",
            total, fps, j1939, errors);

        if (_options.LogTopPgns > 0 && pgnCounts.Count > 0)
        {
            var top = pgnCounts.OrderByDescending(kvp => kvp.Value).Take(_options.LogTopPgns);
            foreach (var (pgn, count) in top)
            {
                _logger.LogDebug("  PGN {Pgn} (0x{Pgn:X}): {Count} frames", pgn, pgn, count);
            }
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("CAN Bus Background Service stopping...");
        _shutdownCts.Cancel();

        _canBus.FrameReceived -= OnFrameReceived;
        _canBus.SignalUpdated -= OnSignalUpdated;

        if (_ipcServer != null)
        {
            await _ipcServer.StopAsync();
            _ipcServer.Dispose();
        }

        await _canBus.StopAsync(cancellationToken);
        await base.StopAsync(cancellationToken);
    }
}

/// <summary>
/// CAN Bus service configuration
/// </summary>
public class CanBusOptions
{
    public bool EnableIpc { get; set; } = true;
    public string IpcPipeName { get; set; } = "fuji-os-canbus";
    public int LogTopPgns { get; set; } = 10;
    public bool AutoReconnect { get; set; } = true;
    public int ReconnectIntervalSeconds { get; set; } = 5;
}

/// <summary>
/// Simple IPC server for CAN data (NamedPipe-based)
/// In production, replace with gRPC for better performance
/// </summary>
public sealed class CanBusIpcServer : IDisposable
{
    private readonly ICanBusService _canBus;
    private readonly J1939Parser _parser;
    private readonly ILogger _logger;
    private NamedPipeServerStream? _pipeServer;
    private Task? _acceptTask;
    private readonly CancellationTokenSource _cts = new();
    private readonly List<StreamWriter> _clients = new();
    private readonly object _clientsLock = new();

    public CanBusIpcServer(ICanBusService canBus, J1939Parser parser, ILogger logger)
    {
        _canBus = canBus;
        _parser = parser;
        _logger = logger;
    }

    public async Task StartAsync(string pipeName, CancellationToken ct = default)
    {
        _pipeServer = new NamedPipeServerStream(
            pipeName,
            PipeDirection.InOut,
            NumberOfServerInstances: 10,
            PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous | PipeOptions.WriteThrough);

        _acceptTask = AcceptClientsAsync(ct);
        _logger.LogInformation("CAN IPC server started on pipe: {PipeName}", pipeName);
    }

    private async Task AcceptClientsAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await _pipeServer!.WaitForConnectionAsync(ct);
                _ = HandleClientAsync(_pipeServer, ct);
            }
            catch (OperationCanceledException) { break; }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error accepting IPC client");
            }
        }
    }

    private async Task HandleClientAsync(NamedPipeServerStream server, CancellationToken ct)
    {
        var reader = new StreamReader(server);
        var writer = new StreamWriter(server) { AutoFlush = true };

        lock (_clientsLock) _clients.Add(writer);

        try
        {
            // Send initial signal cache
            var signals = _canBus.GetAllSignals();
            foreach (var signal in signals.Values)
            {
                await writer.WriteLineAsync(JsonSerializer.Serialize(signal));
            }

            // Handle commands
            while (!ct.IsCancellationRequested && server.IsConnected)
            {
                var line = await reader.ReadLineAsync();
                if (line == null) break;

                await ProcessCommandAsync(line, writer);
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "IPC client disconnected");
        }
        finally
        {
            lock (_clientsLock) _clients.Remove(writer);
        }
    }

    private async Task ProcessCommandAsync(string line, StreamWriter writer)
    {
        try
        {
            var cmd = JsonSerializer.Deserialize<CanIpcCommand>(line);
            if (cmd == null) return;

            switch (cmd.Type)
            {
                case "get_signal":
                    var signal = _canBus.GetLatestSignal(cmd.Pgn ?? 0, cmd.Spn ?? 0);
                    await writer.WriteLineAsync(JsonSerializer.Serialize(new CanIpcResponse
                    {
                        Id = cmd.Id,
                        Success = signal.HasValue,
                        Data = signal
                    }));
                    break;

                case "get_all_signals":
                    await writer.WriteLineAsync(JsonSerializer.Serialize(new CanIpcResponse
                    {
                        Id = cmd.Id,
                        Success = true,
                        Data = _canBus.GetAllSignals().Values
                    }));
                    break;

                case "send_frame":
                    if (cmd.Frame != null)
                    {
                        var sent = await _canBus.SendAsync(cmd.Frame.Value);
                        await writer.WriteLineAsync(JsonSerializer.Serialize(new CanIpcResponse
                        {
                            Id = cmd.Id,
                            Success = sent
                        }));
                    }
                    break;

                case "subscribe":
                    // Client will receive broadcasts automatically
                    await writer.WriteLineAsync(JsonSerializer.Serialize(new CanIpcResponse
                    {
                        Id = cmd.Id,
                        Success = true
                    }));
                    break;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing IPC command");
        }
    }

    public void BroadcastSignal(J1939Signal signal)
    {
        var json = JsonSerializer.Serialize(new CanIpcBroadcast { Signal = signal });
        var deadClients = new List<StreamWriter>();

        lock (_clientsLock)
        {
            foreach (var client in _clients)
            {
                try { client.WriteLine(json); }
                catch { deadClients.Add(client); }
            }
            foreach (var dead in deadClients) _clients.Remove(dead);
        }
    }

    public async Task StopAsync()
    {
        _cts.Cancel();
        if (_acceptTask != null) await _acceptTask;
        _pipeServer?.Dispose();
    }

    public void Dispose() => _cts.Dispose();
}

// IPC Message types
public record CanIpcCommand(string Type, string Id, uint? Pgn, uint? Spn, CanFrame? Frame);
public record CanIpcResponse(string Id, bool Success, object? Data);
public record CanIpcBroadcast(J1939Signal Signal);