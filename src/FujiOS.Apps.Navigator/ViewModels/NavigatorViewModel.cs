namespace FujiOS.Apps.Navigator.ViewModels;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FujiOS.Core.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Web.WebView2.Core;

/// <summary>
/// Navigator ViewModel - Offline MapLibre GL Map with GPS
/// </summary>
public sealed partial class NavigatorViewModel : ObservableObject
{
    private readonly ILogger<NavigatorViewModel> _logger;
    private readonly IGpsService _gps;
    private CoreWebView2? _webView;

    public NavigatorViewModel(ILogger<NavigatorViewModel> logger, IGpsService gps)
    {
        _logger = logger;
        _gps = gps;

        _gps.FixReceived += OnGpsFixReceived;
    }

    [ObservableProperty]
    private string _searchQuery = "";

    [ObservableProperty]
    private string _gpsStatus = "GPS: Searching...";

    public void InitializeWebView(CoreWebView2 webView)
    {
        _webView = webView;
        _webView.AddHostObjectToScript("gpsBridge", new GpsBridge(this));
        _logger.LogInformation("MapLibre WebView initialized");
    }

    private void OnGpsFixReceived(FujiOS.Core.Models.GpsFix fix)
    {
        GpsStatus = $"GPS: {fix.Satellites} SAT, {fix.SpeedKmh:F1} km/h, HDOP {fix.Hdop:F1}";
        UpdateMapLocation(fix.Latitude, fix.Longitude, fix.Heading);
    }

    private void UpdateMapLocation(double lat, double lon, double heading)
    {
        if (_webView == null) return;

        var script = $"window.updateLocation({lat}, {lon}, {heading});";
        _webView.ExecuteScriptAsync(script);
    }

    [RelayCommand]
    private void CenterOnLocation()
    {
        if (_gps.LatestFix is var fix && fix.HasValue)
        {
            UpdateMapLocation(fix.Value.Latitude, fix.Value.Longitude, fix.Value.Heading);
        }
    }

    [RelayCommand]
    private void ToggleLayers()
    {
        _webView?.ExecuteScriptAsync("window.toggleLayers();");
    }

    [RelayCommand]
    private void ToggleRoute()
    {
        _webView?.ExecuteScriptAsync("window.toggleRouteMode();");
    }

    private void OnSearchSubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        var query = args.QueryText ?? sender.Text;
        if (!string.IsNullOrWhiteSpace(query))
        {
            _webView?.ExecuteScriptAsync($"window.search('{query.Replace("'", "\\'")}');");
        }
    }
}

/// <summary>
/// Bridge class for WebView2 to call C# methods
/// </summary>
public sealed class GpsBridge
{
    private readonly NavigatorViewModel _vm;

    public GpsBridge(NavigatorViewModel vm) => _vm = vm;

    public void OnMapClick(double lat, double lon)
    {
        _vm._logger.LogInformation("Map clicked: {Lat}, {Lon}", lat, lon);
    }

    public void OnRouteCalculated(string routeJson)
    {
        _vm._logger.LogInformation("Route calculated");
    }
}