using System;
using System.Security;
using System.Windows;
using System.Windows.Controls;
using Authenticator.Helpers;
using Authenticator.Storage;

namespace Authenticator.Views
{
    /// <summary>
    /// Sets or changes the PIN. The master password is required so that nobody else can do this while the vault is open.
    /// </summary>
    public partial class PinSettingsView : UserControl
    {
        private readonly IShell _shell;

        internal PinSettingsView(IShell shell)
        {
            _shell = shell;
            InitializeComponent();
            TitleText.Text = shell.Session.HasPin ? "Change PIN" : "Set up PIN";
        }

        // Returns an error message, or null if the PIN was saved.
        private static string SetPin(VaultSession session, SecureString masterPassword, SecureString pin)
        {
            if (!session.VerifyPassword(masterPassword))
            {
                return "The master password is incorrect.";
            }

            return session.TrySetPin(pin) ? null : "Windows does not allow the application to remember the vault, so a PIN cannot be used.";
        }

        private void UserControl_Loaded(object sender, RoutedEventArgs e) => MasterPasswordInput.Focus();

        private void CancelButton_Click(object sender, RoutedEventArgs e) => _shell.ShowSettings();

        private async void SaveButton_Click(object sender, RoutedEventArgs e)
        {
            VaultSession session = _shell.Session;

            using (SecureString masterPassword = MasterPasswordInput.SecurePassword)
            using (SecureString pin = PinInput.SecurePassword)
            using (SecureString confirmation = ConfirmationInput.SecurePassword)
            {
                ErrorText.Text = masterPassword.Length == 0
                    ? "Enter the current master password."
                    : PinPolicy.Validate(pin, confirmation) ?? string.Empty;

                if (ErrorText.Text.Length > 0)
                {
                    return;
                }

                try
                {
                    string error = await _shell.RunBusyAsync(() => SetPin(session, masterPassword, pin));

                    if (session.IsLocked)
                    {
                        return;
                    }

                    if (error != null)
                    {
                        ErrorText.Text = error;
                        MasterPasswordInput.Clear();
                        MasterPasswordInput.Focus();
                        return;
                    }

                    _shell.ShowSettings();
                    _shell.ShowToast("PIN saved");
                }
                catch (Exception exception) when (ErrorHelper.IsExpected(exception))
                {
                    ErrorText.Text = ErrorHelper.GetMessage(exception);
                }
            }
        }
    }
}
