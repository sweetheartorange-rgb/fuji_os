using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;

namespace FujiOS.Installer
{
    /// <summary>
    /// FujiOS One-Click Installer
    /// Supports: GUI Mode (default) + Silent Mode (/silent)
    /// </summary>
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            // Parse command line
            var args = Environment.GetCommandLineArgs();
            bool silent = Array.Exists(args, a => a.Equals("/silent", StringComparison.OrdinalIgnoreCase) ||
                                                   a.Equals("-s", StringComparison.OrdinalIgnoreCase) ||
                                                   a.Equals("--silent", StringComparison.OrdinalIgnoreCase));

            if (silent)
            {
                // Silent mode: run installer headless
                _ = RunSilentInstallAsync();
            }
            else
            {
                // GUI mode
                var window = new MainWindow();
                window.Show();
            }
        }

        private async Task RunSilentInstallAsync()
        {
            var installer = new SilentInstaller();
            var success = await installer.RunAsync();
            Environment.Exit(success ? 0 : 1);
        }
    }

    // ============================================================
    // ViewModels
    // ============================================================
    public enum InstallStep
    {
        Welcome,
        Prerequisites,
        Extracting,
        Installing,
        Configuring,
        Services,
        Complete,
        Error
    }

    public partial class InstallerViewModel : ObservableObject
    {
        [ObservableProperty] private InstallStep _currentStep = InstallStep.Welcome;
        [ObservableProperty] private string _statusText = "Ready to install FujiOS";
        [ObservableProperty] private string _detailText = "";
        [ObservableProperty] private double _progressValue = 0;
        [ObservableProperty] private bool _isInstalling = false;
        [ObservableProperty] private bool _canCancel = true;
        [ObservableProperty] private string _versionText = "v1.0.0";
        [ObservableProperty] private string _targetPath = @"C:\Program Files\FujiOS";
        [ObservableProperty] private bool _createDesktopShortcut = true;
        [ObservableProperty] private bool _autoReboot = true;
        [ObservableProperty] private string _logText = "";

        public bool IsWelcome => CurrentStep == InstallStep.Welcome;
        public bool IsProgress => CurrentStep > InstallStep.Welcome && CurrentStep < InstallStep.Complete;
        public bool IsComplete => CurrentStep == InstallStep.Complete;
        public bool IsError => CurrentStep == InstallStep.Error;

        partial void OnCurrentStepChanged(InstallStep value)
        {
            OnPropertyChanged(nameof(IsWelcome));
            OnPropertyChanged(nameof(IsProgress));
            OnPropertyChanged(nameof(IsComplete));
            OnPropertyChanged(nameof(IsError));
        }

        public void AddLog(string message)
        {
            var timestamp = DateTime.Now.ToString("HH:mm:ss");
            LogText = $"[{timestamp}] {message}\n{LogText}";
        }
    }

    // ============================================================
    // Silent Installer (for /silent mode)
    // ============================================================
    public class SilentInstaller
    {
        private readonly ILogger<SilentInstaller> _logger;

        public SilentInstaller()
        {
            using var loggerFactory = LoggerFactory.Create(b => b.AddConsole());
            _logger = loggerFactory.CreateLogger<SilentInstaller>();
        }

        public async Task<bool> RunAsync()
        {
            _logger.LogInformation("=== FujiOS Silent Install Started ===");

            try
            {
                // 1. Check Admin
                if (!IsAdministrator())
                {
                    _logger.LogError("Administrator privileges required");
                    return false;
                }

                // 2. Extract embedded resources
                _logger.LogInformation("Extracting files...");
                var extractPath = await ExtractResourcesAsync();
                if (string.IsNullOrEmpty(extractPath)) return false;

                // 3. Run install-kiosk.ps1
                _logger.LogInformation("Running kiosk installation...");
                var success = await RunInstallScriptAsync(extractPath);
                if (!success) return false;

                _logger.LogInformation("=== Installation Complete ===");
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Installation failed");
                return false;
            }
        }

        private bool IsAdministrator()
        {
            var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
            var principal = new System.Security.Principal.WindowsPrincipal(identity);
            return principal.IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
        }

        private async Task<string?> ExtractResourcesAsync()
        {
            var tempPath = Path.Combine(Path.GetTempPath(), $"FujiOS_Install_{Guid.NewGuid():N}");
            Directory.CreateDirectory(tempPath);

            // Extract embedded FujiOS files
            var assembly = Assembly.GetExecutingAssembly();
            var resourceNames = assembly.GetManifestResourceNames();

            foreach (var resourceName in resourceNames)
            {
                if (resourceName.StartsWith("FujiOS.Installer.Resources."))
                {
                    var relativePath = resourceName.Substring("FujiOS.Installer.Resources.".Length).Replace(".", "\\");
                    var targetPath = Path.Combine(tempPath, relativePath);
                    var targetDir = Path.GetDirectoryName(targetPath);
                    if (!string.IsNullOrEmpty(targetDir)) Directory.CreateDirectory(targetDir);

                    using var stream = assembly.GetManifestResourceStream(resourceName);
                    if (stream != null)
                    {
                        using var fileStream = File.Create(targetPath);
                        await stream.CopyToAsync(fileStream);
                    }
                }
            }

            return tempPath;
        }

        private async Task<bool> RunInstallScriptAsync(string extractPath)
        {
            var scriptPath = Path.Combine(extractPath, "deploy", "install-kiosk.ps1");
            var appPath = Path.Combine(extractPath, "FujiOS", "FujiOS.Shell.exe");

            if (!File.Exists(scriptPath) || !File.Exists(appPath))
            {
                _logger.LogError("Required files not found in extracted resources");
                return false;
            }

            var psi = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-ExecutionPolicy Bypass -File \"{scriptPath}\" -AppPath \"{appPath}\" -Force",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                Verb = "runas"
            };

            using var proc = Process.Start(psi);
            if (proc == null) return false;

            // Read output
            var outputTask = proc.StandardOutput.ReadToEndAsync();
            var errorTask = proc.StandardError.ReadToEndAsync();

            await proc.WaitForExitAsync();

            var output = await outputTask;
            var error = await errorTask;

            _logger.LogInformation(output);
            if (!string.IsNullOrEmpty(error)) _logger.LogError(error);

            return proc.ExitCode == 0;
        }
    }

    // ============================================================
    // Main Window (GUI)
    // ============================================================
    public partial class MainWindow : Window
    {
        private readonly InstallerViewModel _vm;
        private readonly InstallerEngine _engine;
        private CancellationTokenSource? _cts;

        public MainWindow()
        {
            InitializeComponent();
            _vm = new InstallerViewModel();
            DataContext = _vm;
            _engine = new InstallerEngine(_vm);

            Loaded += async (s, e) => await CheckPrerequisitesAsync();
            Closing += (s, e) =>
            {
                if (_vm.IsInstalling && _vm.CanCancel)
                {
                    e.Cancel = true;
                    _ = ShowCancelConfirmAsync();
                }
            };
        }

        private async Task CheckPrerequisitesAsync()
        {
            _vm.CurrentStep = InstallStep.Prerequisites;
            _vm.StatusText = "Checking prerequisites...";

            var checks = new[]
            {
                ("Admin Rights", IsAdministrator()),
                ("Windows 10/11", IsWindows10Or11()),
                ("Disk Space (>2GB)", HasDiskSpace()),
                ("Target Path Writable", IsPathWritable(_vm.TargetPath))
            };

            foreach (var (name, passed) in checks)
            {
                _vm.AddLog($"{(passed ? "✅" : "❌")} {name}");
                if (!passed)
                {
                    _vm.CurrentStep = InstallStep.Error;
                    _vm.StatusText = $"Prerequisite failed: {name}";
                    return;
                }
            }

            _vm.AddLog("All prerequisites passed");
            _vm.CurrentStep = InstallStep.Welcome;
            _vm.StatusText = "Ready to install FujiOS Kiosk OS";
        }

        private bool IsAdministrator()
        {
            var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
            var principal = new System.Security.Principal.WindowsPrincipal(identity);
            return principal.IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
        }

        private bool IsWindows10Or11()
        {
            var version = Environment.OSVersion.Version;
            return version.Major >= 10 && version.Build >= 19041;
        }

        private bool HasDiskSpace()
        {
            var drive = Path.GetPathRoot(_vm.TargetPath) ?? "C:\\";
            var di = new DriveInfo(drive);
            return di.AvailableFreeSpace > 2L * 1024 * 1024 * 1024; // 2GB
        }

        private bool IsPathWritable(string path)
        {
            try
            {
                var dir = Path.GetDirectoryName(path) ?? path;
                Directory.CreateDirectory(dir);
                var testFile = Path.Combine(dir, $"test_{Guid.NewGuid():N}.tmp");
                File.WriteAllText(testFile, "test");
                File.Delete(testFile);
                return true;
            }
            catch { return false; }
        }

        [RelayCommand]
        private async Task StartInstallAsync()
        {
            if (_vm.IsInstalling) return;

            _vm.IsInstalling = true;
            _vm.CanCancel = false;
            _vm.ProgressValue = 0;
            _cts = new CancellationTokenSource();

            try
            {
                await _engine.RunAsync(_cts.Token);
                _vm.CurrentStep = InstallStep.Complete;
                _vm.StatusText = "Installation complete!";
                _vm.ProgressValue = 100;

                if (_vm.AutoReboot)
                {
                    _vm.StatusText = "Rebooting in 10 seconds...";
                    await Task.Delay(10000);
                    RebootSystem();
                }
            }
            catch (OperationCanceledException)
            {
                _vm.CurrentStep = InstallStep.Welcome;
                _vm.StatusText = "Installation cancelled";
                _vm.IsInstalling = false;
                _vm.CanCancel = true;
            }
            catch (Exception ex)
            {
                _vm.CurrentStep = InstallStep.Error;
                _vm.StatusText = $"Error: {ex.Message}";
                _vm.AddLog($"❌ {ex}");
                _vm.IsInstalling = false;
                _vm.CanCancel = true;
            }
        }

        [RelayCommand]
        private async Task CancelInstallAsync()
        {
            _cts?.Cancel();
        }

        [RelayCommand]
        private void SelectTargetPath()
        {
            var dialog = new System.Windows.Forms.FolderBrowserDialog
            {
                Description = "Select FujiOS installation folder",
                SelectedPath = _vm.TargetPath,
                ShowNewFolderButton = true
            };

            if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            {
                _vm.TargetPath = dialog.SelectedPath;
            }
        }

        [RelayCommand]
        private void OpenLogFolder()
        {
            var logPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "FujiOS", "Logs");
            if (Directory.Exists(logPath))
                Process.Start(new ProcessStartInfo(logPath) { UseShellExecute = true });
        }

        [RelayCommand]
        private void RebootNow()
        {
            RebootSystem();
        }

        private void RebootSystem()
        {
            var psi = new ProcessStartInfo("shutdown", "/r /t 0 /f") { Verb = "runas", UseShellExecute = true };
            Process.Start(psi);
            Application.Current.Shutdown();
        }

        private async Task ShowCancelConfirmAsync()
        {
            var result = MessageBox.Show(
                "Installation is in progress. Are you sure you want to cancel?",
                "Confirm Cancel",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (result == MessageBoxResult.Yes)
            {
                _cts?.Cancel();
                Close();
            }
        }
    }

    // ============================================================
    // Installer Engine (Background Work)
    // ============================================================
    public class InstallerEngine
    {
        private readonly InstallerViewModel _vm;

        public InstallerEngine(InstallerViewModel vm) => _vm = vm;

        public async Task RunAsync(CancellationToken ct)
        {
            var extractPath = await ExtractResourcesAsync(ct);
            if (string.IsNullOrEmpty(extractPath)) throw new Exception("Failed to extract resources");

            await RunInstallScriptAsync(extractPath, ct);
            await ConfigureSystemAsync(ct);
            await InstallServicesAsync(extractPath, ct);
            await CreateShortcutsAsync(ct);
        }

        private async Task<string?> ExtractResourcesAsync(CancellationToken ct)
        {
            _vm.CurrentStep = InstallStep.Extracting;
            _vm.StatusText = "Extracting FujiOS files...";
            _vm.AddLog("Extracting embedded resources...");

            var tempPath = Path.Combine(Path.GetTempPath(), $"FujiOS_Install_{Guid.NewGuid():N}");
            Directory.CreateDirectory(tempPath);

            var assembly = Assembly.GetExecutingAssembly();
            var resourceNames = assembly.GetManifestResourceNames();
            var fujiResources = resourceNames.Where(r => r.StartsWith("FujiOS.Installer.Resources.")).ToArray();

            _vm.ProgressValue = 0;
            int count = 0;

            foreach (var resourceName in fujiResources)
            {
                ct.ThrowIfCancellationRequested();

                var relativePath = resourceName.Substring("FujiOS.Installer.Resources.".Length).Replace(".", "\\");
                var targetPath = Path.Combine(tempPath, relativePath);
                var targetDir = Path.GetDirectoryName(targetPath);
                if (!string.IsNullOrEmpty(targetDir)) Directory.CreateDirectory(targetDir);

                using var stream = assembly.GetManifestResourceStream(resourceName);
                if (stream != null)
                {
                    using var fileStream = File.Create(targetPath);
                    await stream.CopyToAsync(fileStream, ct);
                }

                count++;
                _vm.ProgressValue = (double)count / fujiResources.Length * 30; // 30% for extraction
            }

            _vm.AddLog($"Extracted {count} files to {tempPath}");
            return tempPath;
        }

        private async Task RunInstallScriptAsync(string extractPath, CancellationToken ct)
        {
            _vm.CurrentStep = InstallStep.Installing;
            _vm.StatusText = "Running kiosk installation script...";
            _vm.ProgressValue = 35;

            var scriptPath = Path.Combine(extractPath, "deploy", "install-kiosk.ps1");
            var appPath = Path.Combine(_vm.TargetPath, "FujiOS.Shell.exe");

            if (!File.Exists(scriptPath))
                throw new FileNotFoundException("install-kiosk.ps1 not found", scriptPath);

            // Ensure target directory exists
            Directory.CreateDirectory(_vm.TargetPath);

            // Copy FujiOS files to target first
            _vm.AddLog("Copying FujiOS to target directory...");
            var sourceFujiOS = Path.Combine(extractPath, "FujiOS");
            if (Directory.Exists(sourceFujiOS))
            {
                CopyDirectory(sourceFujiOS, _vm.TargetPath, true);
            }

            _vm.ProgressValue = 45;

            var psi = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-ExecutionPolicy Bypass -File \"{scriptPath}\" -AppPath \"{appPath}\" -Force",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                Verb = "runas",
                WorkingDirectory = Path.GetDirectoryName(scriptPath)
            };

            using var proc = Process.Start(psi);
            if (proc == null) throw new Exception("Failed to start PowerShell");

            // Read output in real-time
            var outputTask = ReadStreamAsync(proc.StandardOutput, line => _vm.AddLog($"[PS] {line}"));
            var errorTask = ReadStreamAsync(proc.StandardError, line => _vm.AddLog($"[ERR] {line}"));

            await proc.WaitForExitAsync(ct);

            await outputTask;
            await errorTask;

            if (proc.ExitCode != 0)
                throw new Exception($"Install script failed with exit code {proc.ExitCode}");

            _vm.ProgressValue = 70;
            _vm.AddLog("Kiosk installation script completed successfully");
        }

        private async Task ReadStreamAsync(StreamReader reader, Action<string> onLine)
        {
            while (!reader.EndOfStream)
            {
                var line = await reader.ReadLineAsync();
                if (line != null) onLine(line);
            }
        }

        private async Task ConfigureSystemAsync(CancellationToken ct)
        {
            _vm.CurrentStep = InstallStep.Configuring;
            _vm.StatusText = "Applying system configuration...";
            _vm.ProgressValue = 75;

            // Apply kiosk.reg
            var regPath = Path.Combine(_vm.TargetPath, "deploy", "kiosk.reg");
            if (File.Exists(regPath))
            {
                _vm.AddLog("Applying registry settings...");
                var psi = new ProcessStartInfo("reg.exe", $"import \"{regPath}\"")
                {
                    Verb = "runas", UseShellExecute = true, CreateNoWindow = true
                };
                Process.Start(psi)?.WaitForExit();
            }

            _vm.ProgressValue = 80;
        }

        private async Task InstallServicesAsync(string extractPath, CancellationToken ct)
        {
            _vm.CurrentStep = InstallStep.Services;
            _vm.StatusText = "Installing Windows Services...";
            _vm.ProgressValue = 85;

            var nssmPath = Path.Combine(_vm.TargetPath, "nssm.exe");
            if (!File.Exists(nssmPath))
            {
                _vm.AddLog("Downloading NSSM...");
                await DownloadNssmAsync(nssmPath, ct);
            }

            var services = new[]
            {
                ("FujiOS-CanBus", "FujiOS.Shell.exe", "--service CanBus"),
                ("FujiOS-Gps", "FujiOS.Shell.exe", "--service Gps"),
                ("FujiOS-Power", "FujiOS.Shell.exe", "--service Power"),
                ("FujiOS-Network", "FujiOS.Shell.exe", "--service Network"),
                ("FujiOS-Update", "FujiOS.Shell.exe", "--service Update")
            };

            foreach (var (name, exe, args) in services)
            {
                ct.ThrowIfCancellationRequested();
                _vm.AddLog($"Installing service: {name}");

                var psi = new ProcessStartInfo(nssmPath, $"install {name} \"{exe}\" {args}")
                {
                    Verb = "runas", UseShellExecute = true, CreateNoWindow = true
                };
                Process.Start(psi)?.WaitForExit();

                psi = new ProcessStartInfo(nssmPath, $"set {name} Start SERVICE_AUTO_START")
                {
                    Verb = "runas", UseShellExecute = true, CreateNoWindow = true
                };
                Process.Start(psi)?.WaitForExit();

                psi = new ProcessStartInfo(nssmPath, $"set {name} AppDirectory \"{_vm.TargetPath}\"")
                {
                    Verb = "runas", UseShellExecute = true, CreateNoWindow = true
                };
                Process.Start(psi)?.WaitForExit();

                psi = new ProcessStartInfo(nssmPath, $"start {name}")
                {
                    Verb = "runas", UseShellExecute = true, CreateNoWindow = true
                };
                Process.Start(psi)?.WaitForExit();
            }

            _vm.ProgressValue = 95;
        }

        private async Task DownloadNssmAsync(string targetPath, CancellationToken ct)
        {
            using var http = new HttpClient();
            var url = "https://nssm.cc/release/nssm-2.24.zip";
            var zipPath = Path.Combine(Path.GetTempPath(), "nssm.zip");

            var response = await http.GetAsync(url, ct);
            response.EnsureSuccessStatusCode();

            using var stream = await response.Content.ReadAsStreamAsync(ct);
            using var file = File.Create(zipPath);
            await stream.CopyToAsync(file, ct);

            // Extract nssm.exe
            using var archive = ZipFile.OpenRead(zipPath);
            var entry = archive.GetEntry("nssm-2.24/win64/nssm.exe");
            if (entry != null)
            {
                entry.ExtractToFile(targetPath, true);
            }

            File.Delete(zipPath);
            _vm.AddLog("NSSM downloaded and extracted");
        }

        private async Task CreateShortcutsAsync(CancellationToken ct)
        {
            _vm.StatusText = "Creating shortcuts...";
            _vm.ProgressValue = 98;

            if (_vm.CreateDesktopShortcut)
            {
                var shortcutPath = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                    "FujiOS.lnk");

                var shell = new IWshRuntimeLibrary.WshShell();
                var shortcut = (IWshRuntimeLibrary.IWshShortcut)shell.CreateShortcut(shortcutPath);
                shortcut.TargetPath = Path.Combine(_vm.TargetPath, "FujiOS.Shell.exe");
                shortcut.WorkingDirectory = _vm.TargetPath;
                shortcut.Description = "FujiOS Kiosk OS";
                shortcut.Save();
                _vm.AddLog("Desktop shortcut created");
            }

            _vm.ProgressValue = 100;
        }

        private void CopyDirectory(string source, string target, bool overwrite)
        {
            foreach (var dir in Directory.GetDirectories(source))
                CopyDirectory(dir, Path.Combine(target, Path.GetFileName(dir)), overwrite);

            foreach (var file in Directory.GetFiles(source))
                File.Copy(file, Path.Combine(target, Path.GetFileName(file)), overwrite);
        }
    }
}