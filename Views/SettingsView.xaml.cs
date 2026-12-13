using System;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Authenticator.Storage;

namespace Authenticator.Views
{
    /// <summary>
    /// Shows the preferences. Changes are saved immediately.
    /// </summary>
    public partial class SettingsView : UserControl
    {
        // Zero stands for "never".
        private static readonly int[] s_autoLockMinutes = { 1, 2, 5, 10, 15, 30, 60, 0 };

        private readonly IShell _shell;
        private bool _isLoading;

        internal SettingsView(IShell shell)
        {
            _shell = shell;
            InitializeComponent();

            foreach (int minutes in s_autoLockMinutes)
            {
                AutoLockInput.Items.Add(GetAutoLockText(minutes));
            }

            ShowSettings();
            ExportButton.IsEnabled = shell.Session.Accounts.Count > 0;

            Assembly assembly = Assembly.GetExecutingAssembly();
            VersionText.Text = "Authenticator " + assembly.GetName().Version.ToString(3);
            CopyrightText.Text = assembly.GetCustomAttribute<AssemblyCopyrightAttribute>().Copyright;
        }

        private static string GetAutoLockText(int minutes)
        {
            switch (minutes)
            {
                case 0:
                    return "Never";
                case 1:
                    return "1 minute";
                case 60:
                    return "1 hour";
                default:
                    return $"{minutes} minutes";
            }
        }

        private void ShowSettings()
        {
            VaultSettings settings = _shell.Session.Settings;
            _isLoading = true;
            AutoLockInput.SelectedIndex = Array.IndexOf(s_autoLockMinutes, settings.AutoLockMinutes);
            LockWithWindowsCheckBox.IsChecked = settings.LockWithWindows;
            ClearClipboardCheckBox.IsChecked = settings.ClearClipboard;
            AlwaysOnTopCheckBox.IsChecked = _shell.IsAlwaysOnTop;
            _isLoading = false;

            bool hasPin = _shell.Session.HasPin;
            PinButton.Content = hasPin ? "Change PIN" : "Set up PIN";
            RemovePinPanel.Visibility = hasPin ? Visibility.Visible : Visibility.Collapsed;
        }

        private async Task SaveAsync()
        {
            if (_isLoading)
            {
                return;
            }

            VaultSettings settings = new VaultSettings(
                s_autoLockMinutes[AutoLockInput.SelectedIndex],
                LockWithWindowsCheckBox.IsChecked == true,
                ClearClipboardCheckBox.IsChecked == true);

            if (!await _shell.TryChangeAsync(() => _shell.Session.UpdateSettings(settings)) && _shell.Session != null)
            {
                ShowSettings();
            }
        }

        private async void AutoLockInput_SelectionChanged(object sender, SelectionChangedEventArgs e) => await SaveAsync();

        private async void CheckBox_Click(object sender, RoutedEventArgs e) => await SaveAsync();

        private async void AlwaysOnTopCheckBox_Click(object sender, RoutedEventArgs e)
        {
            bool isEnabled = AlwaysOnTopCheckBox.IsChecked == true;
            await _shell.TryChangeAsync(() => _shell.SetAlwaysOnTop(isEnabled));
            AlwaysOnTopCheckBox.IsChecked = _shell.IsAlwaysOnTop;
        }

        private void BackButton_Click(object sender, RoutedEventArgs e) => _shell.ShowAccounts();

        private void ChangePasswordButton_Click(object sender, RoutedEventArgs e) => _shell.ShowChangePassword();

        private void PinButton_Click(object sender, RoutedEventArgs e) => _shell.ShowPinSettings();

        private async void RemovePinButton_Click(object sender, RoutedEventArgs e)
        {
            bool isConfirmed = await _shell.ConfirmAsync(
                "Remove PIN?", "The master password will be required every time the vault is locked.", "Remove", isDestructive: true);

            if (isConfirmed && _shell.Session != null && await _shell.TryChangeAsync(() => _shell.Session.RemovePin()))
            {
                ShowSettings();
                _shell.ShowToast("PIN removed");
            }
        }

        private async void ImportButton_Click(object sender, RoutedEventArgs e) => await new ImportWorkflow(_shell).ImportFileAsync();

        private void ExportButton_Click(object sender, RoutedEventArgs e) => _shell.ShowExport();
    }
}
