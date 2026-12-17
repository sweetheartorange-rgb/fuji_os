namespace FujiOS.Apps.Camera.Views;

using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;

public sealed partial class CameraPage : Page
{
    public CameraPage()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
    {
        await CameraView.EnsureCoreWebView2Async();
        CameraView.CoreWebView2.Settings.AreDefaultScriptDialogsEnabled = false;
        CameraView.CoreWebView2.Settings.IsStatusBarEnabled = false;
        CameraView.CoreWebView2.Settings.AreDevToolsEnabled = false;
    }
}