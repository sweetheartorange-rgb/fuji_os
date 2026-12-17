using System;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using FujiOS.Installer;

namespace FujiOS.Installer
{
    public partial class MainWindow : Window
    {
        private readonly InstallerViewModel _vm;
        private int _currentStepIndex = 0;

        public MainWindow()
        {
            InitializeComponent();
            _vm = new InstallerViewModel();
            DataContext = _vm;

            // Initialize steps
            _vm.Steps = new ObservableCollection<InstallStepViewModel>
            {
                new InstallStepViewModel { Step = InstallStep.Welcome, Title = "Welcome", Description = "Start installation", IsActive = true },
                new InstallStepViewModel { Step = InstallStep.Prerequisites, Title = "Prerequisites", Description = "System checks" },
                new InstallStepViewModel { Step = InstallStep.Extracting, Title = "Extract", Description = "Unpacking files" },
                new InstallStepViewModel { Step = InstallStep.Installing, Title = "Install", Description = "Kiosk setup" },
                new InstallStepViewModel { Step = InstallStep.Configuring, Title = "Configure", Description = "Registry & settings" },
                new InstallStepViewModel { Step = InstallStep.Services, Title = "Services", Description = "Windows services" },
                new InstallStepViewModel { Step = InstallStep.Complete, Title = "Complete", Description = "Ready to reboot" }
            };

            // Bind ProgressOverlay
            ProgressOverlay.DataContext = _vm;
        }

        private void UpdateStepUI(InstallStep step)
        {
            _currentStepIndex = _vm.Steps.IndexOf(_vm.Steps.FirstOrDefault(s => s.Step == step));
            if (_currentStepIndex < 0) _currentStepIndex = 0;

            for (int i = 0; i < _vm.Steps.Count; i++)
            {
                _vm.Steps[i].IsActive = (i == _currentStepIndex);
                _vm.Steps[i].IsDone = (i < _currentStepIndex);
            }
        }

        private void OnNextClick(object sender, RoutedEventArgs e)
        {
            // Welcome -> Prerequisites already done in Loaded
            _vm.CurrentStep = InstallStep.Extracting;
            UpdateStepUI(InstallStep.Extracting);
            HeaderTitle.Text = "Extracting Files";
            HeaderSubtitle.Text = "Unpacking FujiOS to temporary directory";
            _ = ((InstallerViewModel)DataContext).StartInstallAsync();
        }

        private void OnInstallClick(object sender, RoutedEventArgs e)
        {
            // Already installing, this won't be clicked
        }

        private void OnBackClick(object sender, RoutedEventArgs e)
        {
            if (_currentStepIndex > 0)
            {
                _currentStepIndex--;
                var step = _vm.Steps[_currentStepIndex].Step;
                _vm.CurrentStep = step;
                UpdateStepUI(step);
                UpdateHeaderForStep(step);
            }
        }

        private void OnCancelClick(object sender, RoutedEventArgs e)
        {
            var result = MessageBox.Show(
                "Cancel installation? This will leave the system in an inconsistent state.",
                "Confirm Cancel", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (result == MessageBoxResult.Yes)
            {
                Close();
            }
        }

        private void OnRebootClick(object sender, RoutedEventArgs e)
        {
            RebootSystem();
        }

        private void OnCloseClick(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void UpdateHeaderForStep(InstallStep step)
        {
            switch (step)
            {
                case InstallStep.Prerequisites:
                    HeaderTitle.Text = "Checking Prerequisites";
                    HeaderSubtitle.Text = "Verifying system requirements";
                    break;
                case InstallStep.Extracting:
                    HeaderTitle.Text = "Extracting Files";
                    HeaderSubtitle.Text = "Unpacking FujiOS to temporary directory";
                    break;
                case InstallStep.Installing:
                    HeaderTitle.Text = "Installing Kiosk";
                    HeaderSubtitle.Text = "Running installation script";
                    break;
                case InstallStep.Configuring:
                    HeaderTitle.Text = "Configuring System";
                    HeaderSubtitle.Text = "Applying registry and settings";
                    break;
                case InstallStep.Services:
                    HeaderTitle.Text = "Installing Services";
                    HeaderSubtitle.Text = "Setting up background services";
                    break;
                case InstallStep.Complete:
                    HeaderTitle.Text = "Installation Complete!";
                    HeaderSubtitle.Text = "FujiOS is ready. Reboot to start.";
                    break;
            }
        }

        private void RebootSystem()
        {
            var psi = new System.Diagnostics.ProcessStartInfo("shutdown", "/r /t 0 /f")
            {
                Verb = "runas",
                UseShellExecute = true
            };
            System.Diagnostics.Process.Start(psi);
            Application.Current.Shutdown();
        }
    }

    // Step ViewModel for sidebar
    public class InstallStepViewModel : CommunityToolkit.Mvvm.ComponentModel.ObservableObject
    {
        public InstallStep Step { get; set; }

        private string _title = "";
        public string Title { get => _title; set => SetProperty(ref _title, value); }

        private string _description = "";
        public string Description { get => _description; set => SetProperty(ref _description, value); }

        private bool _isActive;
        public bool IsActive { get => _isActive; set => SetProperty(ref _isActive, value); }

        private bool _isDone;
        public bool IsDone { get => _isDone; set => SetProperty(ref _isDone, value); }
    }

    // Bool to Visibility Converter
    public class BoolToVisConverter : System.Windows.Data.IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            if (value is bool b)
            {
                var invert = parameter?.ToString()?.Equals("inverse", StringComparison.OrdinalIgnoreCase) == true;
                return (b ^ invert) ? Visibility.Visible : Visibility.Collapsed;
            }
            return Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}