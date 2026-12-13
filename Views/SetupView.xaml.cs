using System;
using System.Security;
using System.Windows;
using System.Windows.Controls;
using Authenticator.Helpers;
using Authenticator.Storage;

namespace Authenticator.Views
{
    /// <summary>
    /// Creates the vault when the application is started for the first time.
    /// </summary>
    public partial class SetupView : UserControl
    {
        private readonly IShell _shell;

        internal SetupView(IShell shell)
        {
            _shell = shell;
            InitializeComponent();
        }

        private void UserControl_Loaded(object sender, RoutedEventArgs e) => PasswordInput.Focus();

        private async void CreateButton_Click(object sender, RoutedEventArgs e)
        {
            using (SecureString password = PasswordInput.SecurePassword)
            using (SecureString confirmation = ConfirmationInput.SecurePassword)
            using (SecureString pin = PinInput.SecurePassword)
            using (SecureString pinConfirmation = PinConfirmationInput.SecurePassword)
            {
                bool hasPin = pin.Length > 0 || pinConfirmation.Length > 0;

                ErrorText.Text = PasswordPolicy.Validate(password, confirmation, PasswordPolicy.MinMasterLength)
                    ?? (hasPin ? PinPolicy.Validate(pin, pinConfirmation) : null)
                    ?? string.Empty;

                if (ErrorText.Text.Length > 0)
                {
                    return;
                }

                try
                {
                    VaultSession session = await _shell.RunBusyAsync(
                        () => VaultSession.Create(VaultSession.DefaultPath, password, hasPin ? pin : null));
                    PasswordInput.Clear();
                    ConfirmationInput.Clear();
                    PinInput.Clear();
                    PinConfirmationInput.Clear();
                    _shell.OpenSession(session);
                }
                catch (Exception exception) when (ErrorHelper.IsExpected(exception))
                {
                    ErrorText.Text = ErrorHelper.GetMessage(exception);
                }
            }
        }
    }
}
