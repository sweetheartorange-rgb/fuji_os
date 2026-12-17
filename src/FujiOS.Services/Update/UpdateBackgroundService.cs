namespace FujiOS.Services.Update;

using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

/// <summary>
/// OTA Update Background Service
/// Checks for updates, downloads, and installs MSIX packages silently
/// </summary>
public sealed class UpdateBackgroundService : BackgroundService
{
    private readonly ILogger<UpdateBackgroundService> _logger;
    private readonly UpdateOptions _options;
    private readonly HttpClient _httpClient;
    private UpdateIpcServer? _ipcServer;

    public UpdateBackgroundService(
        ILogger<UpdateBackgroundService> logger,
        IOptions<UpdateOptions> options,
        HttpClient httpClient)
    {
        _logger = logger;
        _options = options.Value;
        _httpClient = httpClient;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Update Background Service starting...");

        if (_options.EnableIpc)
        {
            _ipcServer = new UpdateIpcServer(this, _logger);
            await _ipcServer.StartAsync(_options.IpcPipeName, stoppingToken);
        }

        // Initial check
        if (_options.CheckOnStartup)
        {
            await CheckForUpdatesAsync(stoppingToken);
        }

        // Periodic checks
        var timer = new PeriodicTimer(TimeSpan.FromHours(_options.CheckIntervalHours));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await CheckForUpdatesAsync(stoppingToken);
        }
    }

    public async Task<UpdateCheckResult> CheckForUpdatesAsync(CancellationToken ct = default)
    {
        try
        {
            _logger.LogInformation("Checking for updates at {Url}", _options.UpdateManifestUrl);

            var response = await _httpClient.GetAsync(_options.UpdateManifestUrl, ct);
            if (!response.IsSuccessStatusCode)
            {
                return new UpdateCheckResult(false, $"HTTP {response.StatusCode}", null);
            }

            var json = await response.Content.ReadAsStringAsync(ct);
            var manifest = System.Text.Json.JsonSerializer.Deserialize<UpdateManifest>(json);
            if (manifest == null)
            {
                return new UpdateCheckResult(false, "Invalid manifest", null);
            }

            var currentVersion = GetCurrentVersion();
            if (manifest.Version <= currentVersion)
            {
                _logger.LogInformation("No update available. Current: {Current}, Latest: {Latest}", currentVersion, manifest.Version);
                return new UpdateCheckResult(false, "Up to date", manifest);
            }

            _logger.LogInformation("Update available: {Current} -> {Latest}", currentVersion, manifest.Version);
            _ipcServer?.BroadcastUpdateAvailable(manifest);

            if (_options.AutoDownload)
            {
                return await DownloadAndInstallAsync(manifest, ct);
            }

            return new UpdateCheckResult(true, "Update available", manifest);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Update check failed");
            return new UpdateCheckResult(false, ex.Message, null);
        }
    }

    public async Task<UpdateCheckResult> DownloadUpdateAsync(UpdateManifest manifest, CancellationToken ct = default)
    {
        _ipcServer?.BroadcastDownloadProgress(0, "Starting download...");

        try
        {
            var packagePath = Path.Combine(Path.GetTempPath(), $"FujiOS_{manifest.Version}.msix");
            using var stream = await _httpClient.GetStreamAsync(manifest.PackageUrl, ct);
            using var file = File.Create(packagePath);

            var totalBytes = manifest.PackageSizeBytes;
            var buffer = new byte[81920];
            long downloaded = 0;
            int read;

            while ((read = await stream.ReadAsync(buffer, ct)) > 0)
            {
                await file.WriteAsync(buffer.AsMemory(0, read), ct);
                downloaded += read;

                if (totalBytes > 0)
                {
                    var progress = (int)((double)downloaded / totalBytes * 100);
                    _ipcServer?.BroadcastDownloadProgress(progress, $"Downloading... {progress}%");
                }
            }

            _ipcServer?.BroadcastDownloadProgress(100, "Download complete. Ready to install.");
            _logger.LogInformation("Update downloaded to {Path}", packagePath);

            return new UpdateCheckResult(true, "Download complete", manifest);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Update download failed");
            _ipcServer?.BroadcastInstallComplete(false, ex.Message);
            return new UpdateCheckResult(false, ex.Message, manifest);
        }
    }

    public async Task<UpdateCheckResult> InstallUpdateAsync(UpdateManifest manifest, CancellationToken ct = default)
    {
        _ipcServer?.BroadcastDownloadProgress(100, "Installing...");

        try
        {
            var packagePath = Path.Combine(Path.GetTempPath(), $"FujiOS_{manifest.Version}.msix");
            if (!File.Exists(packagePath))
            {
                return new UpdateCheckResult(false, "Package not found. Download first.", manifest);
            }

            var installResult = await InstallMsixAsync(packagePath, ct);

            if (installResult.Success)
            {
                _ipcServer?.BroadcastInstallComplete(true, "Update installed successfully. Restart required.");
                _logger.LogInformation("Update installed successfully, restart required");
            }
            else
            {
                _ipcServer?.BroadcastInstallComplete(false, installResult.Error);
            }

            return new UpdateCheckResult(installResult.Success, installResult.Error ?? "Done", manifest);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Update install failed");
            _ipcServer?.BroadcastInstallComplete(false, ex.Message);
            return new UpdateCheckResult(false, ex.Message, manifest);
        }
    }

    private async Task<(bool Success, string? Error)> InstallMsixAsync(string packagePath, CancellationToken ct)
    {
        // Use Add-AppxPackage PowerShell or Windows.Management.Deployment API
        // For production, use PackageManager API from Windows.Management.Deployment
        var psi = new System.Diagnostics.ProcessStartInfo
        {
            FileName = "powershell.exe",
            Arguments = $"-Command \"Add-AppxPackage -Path '{packagePath}' -ForceApplicationShutdown\"",
            Verb = "runas", // Requires admin
            UseShellExecute = true,
            WindowStyle = System.Diagnostics.ProcessWindowStyle.Hidden
        };

        try
        {
            using var proc = System.Diagnostics.Process.Start(psi);
            if (proc == null) return (false, "Failed to start installer");
            await proc.WaitForExitAsync(ct);
            return proc.ExitCode == 0 ? (true, null) : (false, $"Exit code: {proc.ExitCode}");
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    private Version GetCurrentVersion()
    {
        var asm = System.Reflection.Assembly.GetExecutingAssembly();
        var ver = asm.GetName().Version;
        return ver ?? new Version(1, 0, 0);
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Update Background Service stopping...");
        _ipcServer?.Dispose();
        await base.StopAsync(cancellationToken);
    }
}

public class UpdateOptions
{
    public bool EnableIpc { get; set; } = true;
    public string IpcPipeName { get; set; } = "fuji-os-update";
    public string UpdateManifestUrl { get; set; } = "https://updates.fuji-os.example.com/manifest.json";
    public bool CheckOnStartup { get; set; } = true;
    public int CheckIntervalHours { get; set; } = 6;
    public bool AutoDownload { get; set; } = false;  // Require manual confirm for kiosk
    public bool AutoInstall { get; set; } = false;
    public string? RequiredMinVersion { get; set; }
}

public record UpdateManifest(
    Version Version,
    string PackageUrl,
    long PackageSizeBytes,
    string ReleaseNotes,
    string MinOsVersion,
    string[] RequiredCapabilities,
    DateTime ReleaseDate,
    string Signature
);

public record UpdateCheckResult(bool UpdateAvailable, string Message, UpdateManifest? Manifest);

// Update IPC
public sealed class UpdateIpcServer : IDisposable
{
    private readonly UpdateBackgroundService _service;
    private readonly ILogger _logger;
    private NamedPipeServerStream? _server;
    private readonly CancellationTokenSource _cts = new();
    private readonly List<StreamWriter> _clients = new();
    private readonly object _lock = new();

    public UpdateIpcServer(UpdateBackgroundService service, ILogger logger)
    {
        _service = service;
        _logger = logger;
    }

    public async Task StartAsync(string pipeName, CancellationToken ct)
    {
        _server = new NamedPipeServerStream(pipeName, PipeDirection.InOut, 3,
            PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
        _ = AcceptAsync(ct);
        _logger.LogInformation("Update IPC server started: {Pipe}", pipeName);
    }

    private async Task AcceptAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await _server!.WaitForConnectionAsync(ct);
                var reader = new StreamReader(_server);
                var writer = new StreamWriter(_server) { AutoFlush = true };
                lock (_lock) _clients.Add(writer);

                while (!ct.IsCancellationRequested && _server.IsConnected)
                {
                    var line = await reader.ReadLineAsync();
                    if (line == null) break;
                    await ProcessCommandAsync(line, writer, ct);
                }
            }
            catch (OperationCanceledException) { break; }
            catch { }
        }
    }

    private async Task ProcessCommandAsync(string line, StreamWriter writer, CancellationToken ct)
    {
        try
        {
            var cmd = JsonSerializer.Deserialize<UpdateCommand>(line);
            if (cmd == null) return;

            switch (cmd.Action)
            {
                case "check":
                    var result = await _service.CheckForUpdatesAsync(ct);
                    await writer.WriteLineAsync(JsonSerializer.Serialize(new UpdateResponse(cmd.Id, result)));
                    break;
                case "download":
                    if (cmd.Manifest != null)
                    {
                        var dlResult = await _service.DownloadUpdateAsync(cmd.Manifest, ct);
                        await writer.WriteLineAsync(JsonSerializer.Serialize(new UpdateResponse(cmd.Id, dlResult)));
                    }
                    break;
                case "install":
                    if (cmd.Manifest != null)
                    {
                        var instResult = await _service.InstallUpdateAsync(cmd.Manifest, ct);
                        await writer.WriteLineAsync(JsonSerializer.Serialize(new UpdateResponse(cmd.Id, instResult)));
                    }
                    break;
                case "get_status":
                    await writer.WriteLineAsync(JsonSerializer.Serialize(new UpdateResponse(cmd.Id,
                        new UpdateCheckResult(false, "No update in progress", null))));
                    break;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Update IPC command error");
        }
    }

    public void BroadcastUpdateAvailable(UpdateManifest manifest)
    {
        Broadcast(new { type = "update_available", manifest });
    }

    public void BroadcastDownloadProgress(int percent, string message)
    {
        Broadcast(new { type = "download_progress", percent, message });
    }

    public void BroadcastInstallComplete(bool success, string message)
    {
        Broadcast(new { type = "install_complete", success, message });
    }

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

public record UpdateCommand(string Id, string Action, UpdateManifest? Manifest);
public record UpdateResponse(string Id, UpdateCheckResult Result);