using System;
using System.Security;
using System.Windows;
using System.Windows.Controls;
using Authenticator.Helpers;
using Authenticator.Storage;

namespace Authenticator.Views
{
    /// <summary>
    /// Changes the master password.
    /// </summary>
    public partial class ChangePasswordView : UserControl
    {
        private readonly IShell _shell;

        internal ChangePasswordView(IShell shell)
        {
            _shell = shell;
            InitializeComponent();
        }

        private static bool TryChangePassword(VaultSession session, SecureString currentPassword, SecureString newPassword)
        {
            if (!session.VerifyPassword(currentPassword))
            {
                return false;
            }

            session.ChangePassword(newPassword);
            return true;
        }

        private void UserControl_Loaded(object sender, RoutedEventArgs e) => CurrentInput.Focus();

        private void CancelButton_Click(object sender, RoutedEventArgs e) => _shell.ShowSettings();

        private async void ChangeButton_Click(object sender, RoutedEventArgs e)
        {
            VaultSession session = _shell.Session;

            using (SecureString currentPassword = CurrentInput.SecurePassword)
            using (SecureString newPassword = NewInput.SecurePassword)
            using (SecureString confirmation = ConfirmationInput.SecurePassword)
            {
                ErrorText.Text = currentPassword.Length == 0
                    ? "Enter the current master password."
                    : PasswordPolicy.Validate(newPassword, confirmation, PasswordPolicy.MinMasterLength) ?? string.Empty;

                if (ErrorText.Text.Length > 0)
                {
                    return;
                }

                try
                {
                    bool isChanged = await _shell.RunBusyAsync(() => TryChangePassword(session, currentPassword, newPassword));

                    if (session.IsLocked)
                    {
                        return;
                    }

                    if (!isChanged)
                    {
                        ErrorText.Text = "The current master password is incorrect.";
                        CurrentInput.Clear();
                        CurrentInput.Focus();
                        return;
                    }

                    _shell.ShowSettings();
                    _shell.ShowToast("Master password changed");
                }
                catch (Exception exception) when (ErrorHelper.IsExpected(exception))
                {
                    ErrorText.Text = ErrorHelper.GetMessage(exception);
                }
            }
        }
    }
}
