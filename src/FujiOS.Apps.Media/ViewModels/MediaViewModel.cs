namespace FujiOS.Apps.Media.ViewModels;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using System.Collections.ObjectModel;

/// <summary>
/// Media Player ViewModel - USB/SD Library with MPV.NET backend
/// </summary>
public sealed partial class MediaViewModel : ObservableObject
{
    private readonly ILogger<MediaViewModel> _logger;

    public MediaViewModel(ILogger<MediaViewModel> logger)
    {
        _logger = logger;
        LoadLibrary();
    }

    [ObservableProperty]
    private TrackViewModel _currentTrack = new()
    {
        Title = "No Track Playing",
        Artist = "Select a track",
        Album = "",
        Duration = 0,
        Index = 0
    };

    [ObservableProperty]
    private double _position = 0;

    [ObservableProperty]
    private double _duration = 0;

    [ObservableProperty]
    private string _positionFormatted = "0:00";

    [ObservableProperty]
    private string _durationFormatted = "0:00";

    [ObservableProperty]
    private string _playPauseIcon = "\uE768"; // Play

    [ObservableProperty]
    private bool _isPlaying = false;

    public ObservableCollection<TrackViewModel> Playlist { get; } = new();

    private void LoadLibrary()
    {
        // Scan USB/SD for media files
        var drives = DriveInfo.GetDrives()
            .Where(d => d.IsReady && (d.DriveType == DriveType.Removable || d.DriveType == DriveType.Fixed))
            .ToList();

        var extensions = new[] { ".mp3", ".flac", ".wav", ".m4a", ".mp4", ".mkv", ".avi" };
        int index = 1;

        foreach (var drive in drives)
        {
            try
            {
                var files = Directory.GetFiles(drive.RootDirectory.FullName, "*.*", SearchOption.AllDirectories)
                    .Where(f => extensions.Contains(Path.GetExtension(f).ToLower()))
                    .OrderBy(f => f)
                    .Take(500); // Limit for performance

                foreach (var file in files)
                {
                    Playlist.Add(new TrackViewModel
                    {
                        Index = index++,
                        Title = Path.GetFileNameWithoutExtension(file),
                        Artist = "Unknown Artist",
                        Album = "Unknown Album",
                        Duration = 180, // TODO: Read from metadata
                        FilePath = file
                    });
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to scan drive {Drive}", drive.Name);
            }
        }

        _logger.LogInformation("Media library loaded: {Count} tracks", Playlist.Count);
    }

    [RelayCommand]
    private void PlayPause()
    {
        IsPlaying = !IsPlaying;
        PlayPauseIcon = IsPlaying ? "\uE769" : "\uE768"; // Pause : Play
        // TODO: Control MPV.NET
    }

    [RelayCommand]
    private void Previous() => _logger.LogInformation("Previous track");

    [RelayCommand]
    private void Next() => _logger.LogInformation("Next track");

    [RelayCommand]
    private void Shuffle() => _logger.LogInformation("Shuffle toggled");

    [RelayCommand]
    private void Repeat() => _logger.LogInformation("Repeat toggled");

    partial void OnPositionChanged(double value)
    {
        PositionFormatted = TimeSpan.FromSeconds(value).ToString(@"m\:ss");
    }

    partial void OnDurationChanged(double value)
    {
        DurationFormatted = TimeSpan.FromSeconds(value).ToString(@"m\:ss");
    }
}

/// <summary>
/// Track ViewModel
/// </summary>
public sealed partial class TrackViewModel : ObservableObject
{
    [ObservableProperty]
    private int _index;

    [ObservableProperty]
    private string _title = "";

    [ObservableProperty]
    private string _artist = "";

    [ObservableProperty]
    private string _album = "";

    [ObservableProperty]
    private double _duration;

    [ObservableProperty]
    private string _filePath = "";

    [ObservableProperty]
    private IRelayCommand? _playCommand;

    public TrackViewModel()
    {
        PlayCommand = new RelayCommand(Play);
    }

    private void Play()
    {
        // TODO: Send to MPV.NET
    }
}