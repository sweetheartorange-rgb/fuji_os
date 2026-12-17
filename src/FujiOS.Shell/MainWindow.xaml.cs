namespace FujiOS.Shell;

using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.Graphics;

/// <summary>
/// Main Window - Full-screen Kiosk Mode
/// </summary>
public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        // Configure for Kiosk/Full-screen
        ConfigureWindow();

        // Handle DPI changes
        this.DpiChanged += OnDpiChanged;
    }

    private void ConfigureWindow()
    {
        // Get AppWindow for advanced control
        var hWnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        var windowId = Win32Interop.GetWindowIdFromWindow(hWnd);
        var appWindow = AppWindow.GetFromWindowId(windowId);

        if (appWindow != null)
        {
            // Full screen
            appWindow.SetPresenter(AppWindowPresenterKind.FullScreen);

            // Hide title bar completely
            var presenter = appWindow.Presenter as OverlappedPresenter;
            if (presenter != null)
            {
                presenter.IsResizable = false;
                presenter.IsMaximizable = false;
                presenter.IsMinimizable = false;
                presenter.SetBorderAndTitleBar(false, false);
            }

            // Set minimum size (prevent accidental resize)
            appWindow.Resize(new SizeInt32(800, 480));
        }

        // Ensure content extends to edges
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(null); // No title bar

        // Background color for loading
        SystemBackdrop = new MicaBackdrop { Kind = MicaKind.Base };
    }

    private void OnDpiChanged(object sender, Windows.Graphics.Display.DisplayInformation dpiChangedEventArgs)
    {
        // Handle DPI scaling for touch targets
        var scale = (float)dpiChangedEventArgs.LogicalDpi / 96.0f;
        // Touch targets should be at least 48dp = 48 * scale pixels
    }
}