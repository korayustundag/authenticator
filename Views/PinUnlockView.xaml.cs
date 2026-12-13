using System;
using System.Security;
using System.Windows;
using System.Windows.Controls;
using Authenticator.Helpers;
using Authenticator.Storage;

namespace Authenticator.Views
{
    /// <summary>
    /// Asks for the PIN after the vault has been unlocked with the master password in this Windows session.
    /// </summary>
    public partial class PinUnlockView : UserControl
    {
        private readonly IShell _shell;
        private readonly int _pinLength;

        internal PinUnlockView(IShell shell)
        {
            _shell = shell;
            InitializeComponent();

            _pinLength = PinStore.GetPinLength(VaultSession.DefaultPath);
            PinInput.MaxLength = _pinLength;
            PromptText.Text = $"Enter your {_pinLength}-digit PIN to unlock the vault.";

            int remainingAttempts = PinStore.GetRemainingAttempts(VaultSession.DefaultPath);

            if (remainingAttempts < PinStore.MaxAttempts)
            {
                ErrorText.Text = GetAttemptsText(remainingAttempts);
            }
        }

        private static string GetAttemptsText(int count) => count == 1 ? "1 attempt left." : $"{count} attempts left.";

        private void UserControl_Loaded(object sender, RoutedEventArgs e) => PinInput.Focus();

        private void MasterPasswordButton_Click(object sender, RoutedEventArgs e) => _shell.ShowUnlock(string.Empty);

        private async void PinInput_PasswordChanged(object sender, RoutedEventArgs e)
        {
            using (SecureString pin = PinInput.SecurePassword)
            {
                // The PIN is checked as soon as it is complete.
                if (pin.Length != _pinLength)
                {
                    return;
                }

                ErrorText.Text = string.Empty;

                try
                {
                    VaultSession session = await _shell.RunBusyAsync(() => VaultSession.TryOpenWithPin(VaultSession.DefaultPath, pin));
                    PinInput.Clear();

                    if (session != null)
                    {
                        _shell.OpenSession(session);
                        return;
                    }

                    ShowRemainingAttempts(PinStore.GetRemainingAttempts(VaultSession.DefaultPath));
                }
                catch (Exception exception) when (ErrorHelper.IsExpected(exception))
                {
                    PinInput.Clear();
                    PinInput.Focus();
                    ErrorText.Text = ErrorHelper.GetMessage(exception);
                }
            }
        }

        private void ShowRemainingAttempts(int count)
        {
            if (count == 0)
            {
                _shell.ShowUnlock("The PIN is no longer accepted. Enter the master password.");
                return;
            }

            ErrorText.Text = "Incorrect PIN. " + GetAttemptsText(count);
            PinInput.Focus();
        }
    }
}
