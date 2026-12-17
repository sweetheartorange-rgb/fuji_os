namespace FujiOS.Apps.Camera.ViewModels;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;

/// <summary>
/// Camera ViewModel - USB UVC Camera with Guide Lines
/// </summary>
public sealed partial class CameraViewModel : ObservableObject
{
    private readonly ILogger<CameraViewModel> _logger;
    private DispatcherTimer? _recordingTimer;
    private TimeSpan _recordingTime;

    public CameraViewModel(ILogger<CameraViewModel> logger)
    {
        _logger = logger;
    }

    [ObservableProperty]
    private bool _isRecording = false;

    [ObservableProperty]
    private string _recordingTime = "00:00";

    [ObservableProperty]
    private bool _showGuidelines = true;

    [ObservableProperty]
    private bool _nightVision = false;

    [ObservableProperty]
    private int _currentCameraIndex = 0;

    [RelayCommand]
    private void SwitchCamera()
    {
        // TODO: Enumerate and switch cameras
        CurrentCameraIndex = (CurrentCameraIndex + 1) % 2;
        _logger.LogInformation("Switched to camera {Index}", CurrentCameraIndex);
    }

    [RelayCommand]
    private void ToggleRecording()
    {
        IsRecording = !IsRecording;

        if (IsRecording)
        {
            _recordingTime = TimeSpan.Zero;
            RecordingTime = "00:00";
            _recordingTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _recordingTimer.Tick += (s, e) =>
            {
                _recordingTime += TimeSpan.FromSeconds(1);
                RecordingTime = _recordingTime.ToString(@"mm\:ss");
            };
            _recordingTimer.Start();
            _logger.LogInformation("Recording started");
        }
        else
        {
            _recordingTimer?.Stop();
            _logger.LogInformation("Recording stopped, duration: {Time}", _recordingTime);
        }
    }

    [RelayCommand]
    private void CapturePhoto()
    {
        _logger.LogInformation("Photo captured");
        // TODO: Save frame from WebView2
    }

    [RelayCommand]
    private void ToggleGuidelines()
    {
        ShowGuidelines = !ShowGuidelines;
        _logger.LogInformation("Guidelines: {State}", ShowGuidelines ? "ON" : "OFF");
    }

    [RelayCommand]
    private void ToggleNightVision()
    {
        NightVision = !NightVision;
        _logger.LogInformation("Night Vision: {State}", NightVision ? "ON" : "OFF");
    }
}