using System;
using System.IO;
using System.Security;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Authenticator.Helpers;
using Authenticator.Storage;

namespace Authenticator.Views
{
    /// <summary>
    /// Asks for the master password.
    /// </summary>
    public partial class UnlockView : UserControl
    {
        private readonly IShell _shell;

        internal UnlockView(IShell shell, string message)
        {
            _shell = shell;
            InitializeComponent();
            ErrorText.Text = message;
        }

        private void UserControl_Loaded(object sender, RoutedEventArgs e) => PasswordInput.Focus();

        private void PasswordInput_KeyChanged(object sender, KeyEventArgs e) => UpdateCapsLock();

        private void PasswordInput_GotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e) => UpdateCapsLock();

        private void UpdateCapsLock()
        {
            CapsLockText.Visibility = Keyboard.IsKeyToggled(Key.CapsLock) ? Visibility.Visible : Visibility.Collapsed;
        }

        private async void UnlockButton_Click(object sender, RoutedEventArgs e)
        {
            using (SecureString password = PasswordInput.SecurePassword)
            {
                if (password.Length == 0)
                {
                    ErrorText.Text = "Enter the master password.";
                    return;
                }

                ErrorText.Text = string.Empty;

                try
                {
                    VaultSession session = await _shell.RunBusyAsync(() => VaultSession.Open(VaultSession.DefaultPath, password));
                    PasswordInput.Clear();
                    _shell.OpenSession(session);
                }
                catch (Exception exception) when (ErrorHelper.IsExpected(exception))
                {
                    ErrorText.Text = ErrorHelper.GetMessage(exception);
                    PasswordInput.Clear();
                    PasswordInput.Focus();
                }
            }
        }

        private async void StartOverButton_Click(object sender, RoutedEventArgs e)
        {
            bool isConfirmed = await _shell.ConfirmAsync(
                "Start with a new vault?",
                "A vault cannot be recovered without its master password, or after Windows was reinstalled. You can create a new, empty vault and import a backup into it.\n\nThe current vault file is renamed, not deleted.",
                "Start over",
                isDestructive: true);

            if (!isConfirmed)
            {
                PasswordInput.Focus();
                return;
            }

            try
            {
                if (File.Exists(VaultSession.DefaultPath))
                {
                    VaultSession.SetAside(VaultSession.DefaultPath);
                }

                _shell.ShowSetup();
            }
            catch (Exception exception) when (ErrorHelper.IsExpected(exception))
            {
                ErrorText.Text = ErrorHelper.GetMessage(exception);
            }
        }
    }
}
