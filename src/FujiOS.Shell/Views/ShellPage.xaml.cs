namespace FujiOS.Shell.Views;

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using FujiOS.Shell.ViewModels;

/// <summary>
/// Shell Page - Main Kiosk Layout with Status Bar, Content Frame, Bottom Dock
/// </summary>
public sealed partial class ShellPage : Page
{
    private ShellViewModel? _viewModel;
    private DispatcherTimer? _clockTimer;

    public ShellPage()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _viewModel = (ShellViewModel?)DataContext;

        // Start clock timer
        _clockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _clockTimer.Tick += (s, e) => UpdateTime();
        _clockTimer.Start();
        UpdateTime();

        // Navigate to Home by default
        ContentFrame.Navigate(typeof(HomePage));

        // Subscribe to IPC events for status updates
        SubscribeToStatusUpdates();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        _clockTimer?.Stop();
        _clockTimer = null;
    }

    private void UpdateTime()
    {
        TimeText.Text = DateTime.Now.ToString("HH:mm");
    }

    private void SubscribeToStatusUpdates()
    {
        // TODO: Connect to IPC clients for CAN, GPS, Power, Network status
        // This will be implemented when background services are running
    }

    // Navigation Button Handlers
    private void OnNavHomeClick(object sender, RoutedEventArgs e)
        => ContentFrame.Navigate(typeof(HomePage));

    private void OnNavMapClick(object sender, RoutedEventArgs e)
        => ContentFrame.Navigate(typeof(NavigatorPage));

    private void OnNavMediaClick(object sender, RoutedEventArgs e)
        => ContentFrame.Navigate(typeof(MediaPage));

    private void OnNavExcavatorClick(object sender, RoutedEventArgs e)
        => ContentFrame.Navigate(typeof(ExcavatorPage));

    private void OnNavCameraClick(object sender, RoutedEventArgs e)
        => ContentFrame.Navigate(typeof(CameraPage));

    private void OnNavPhoneClick(object sender, RoutedEventArgs e)
        => ContentFrame.Navigate(typeof(PhonePage)); // TODO: Create

    private void OnNavSettingsClick(object sender, RoutedEventArgs e)
        => ContentFrame.Navigate(typeof(SettingsPage));

    private void OnVoiceClick(object sender, RoutedEventArgs e)
    {
        // TODO: Voice command activation
        _viewModel?.ActivateVoiceCommand();
    }

    private void OnQuickSettingsClick(object sender, RoutedEventArgs e)
    {
        QuickSettingsFlyout.ShowAt(sender as FrameworkElement);
    }

    private void OnOpenSettingsClick(object sender, RoutedEventArgs e)
    {
        QuickSettingsFlyout.Hide();
        ContentFrame.Navigate(typeof(SettingsPage));
    }

    private void OnKioskExitClick(object sender, RoutedEventArgs e)
    {
        // Hidden developer exit - requires long press or secret gesture in production
        QuickSettingsFlyout.Hide();
        Application.Current.Exit();
    }
}