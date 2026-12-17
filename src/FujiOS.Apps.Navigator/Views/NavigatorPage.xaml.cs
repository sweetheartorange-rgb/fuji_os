namespace FujiOS.Apps.Navigator.Views;

using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;
using FujiOS.Apps.Navigator.ViewModels;

public sealed partial class NavigatorPage : Page
{
    private NavigatorViewModel? _viewModel;

    public NavigatorPage()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private void OnLoaded(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
    {
        _viewModel = (NavigatorViewModel?)DataContext;
    }

    private async void OnNavigationStarting(WebView2 sender, CoreWebView2NavigationStartingEventArgs args)
    {
        // Allow only local/https
        if (!args.Uri.StartsWith("https://") && !args.Uri.StartsWith("ms-appx-web://"))
        {
            args.Cancel = true;
        }
    }

    private void OnNavigationCompleted(WebView2 sender, CoreWebView2NavigationCompletedEventArgs args)
    {
        if (args.IsSuccess)
        {
            // WebView ready
        }
    }

    private void OnWebViewInitialized(WebView2 sender, CoreWebView2InitializationCompletedEventArgs args)
    {
        if (args.IsSuccess)
        {
            sender.CoreWebView2.Settings.AreDefaultScriptDialogsEnabled = false;
            sender.CoreWebView2.Settings.IsStatusBarEnabled = false;
            sender.CoreWebView2.Settings.AreDevToolsEnabled = false; // Disable in production

            // Initialize ViewModel with WebView
            if (sender.CoreWebView2 != null && _viewModel != null)
            {
                _viewModel.InitializeWebView(sender.CoreWebView2);
            }
        }
    }

    private void OnSearchSubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        _viewModel?.SearchCommand.Execute(args.QueryText ?? sender.Text);
    }
}