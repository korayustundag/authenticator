using System;
using System.Globalization;
using System.Security;
using System.Windows;
using System.Windows.Controls;
using Authenticator.Helpers;
using Authenticator.Storage;
using Authenticator.Transfer;
using Microsoft.Win32;

namespace Authenticator.Views
{
    /// <summary>
    /// Writes all accounts to a file. The master password is required because the file contains the secret keys.
    /// </summary>
    public partial class ExportView : UserControl
    {
        private readonly IShell _shell;

        internal ExportView(IShell shell)
        {
            _shell = shell;
            InitializeComponent();
        }

        private static bool TryExport(VaultSession session, string path, bool isEncrypted, SecureString masterPassword, SecureString backupPassword)
        {
            if (!session.VerifyPassword(masterPassword))
            {
                return false;
            }

            if (isEncrypted)
            {
                AccountTransfer.WriteEncryptedBackup(path, session.Accounts, backupPassword);
            }
            else
            {
                AccountTransfer.WriteLinks(path, session.Accounts);
            }

            return true;
        }

        private static string ChoosePath(bool isEncrypted)
        {
            SaveFileDialog dialog = new SaveFileDialog
            {
                Title = "Export accounts",
                FileName = "Authenticator-" + DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                DefaultExt = isEncrypted ? ".authbackup" : ".txt",
                Filter = isEncrypted ? "Encrypted backup (*.authbackup)|*.authbackup" : "Text file with otpauth links (*.txt)|*.txt"
            };

            return dialog.ShowDialog(Application.Current.MainWindow) == true ? dialog.FileName : null;
        }

        private void Format_Checked(object sender, RoutedEventArgs e)
        {
            // The event is also raised while the view is being created.
            if (BackupPasswordPanel == null)
            {
                return;
            }

            bool isEncrypted = EncryptedOption.IsChecked == true;
            BackupPasswordPanel.Visibility = isEncrypted ? Visibility.Visible : Visibility.Collapsed;
            PlainWarning.Visibility = isEncrypted ? Visibility.Collapsed : Visibility.Visible;
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e) => _shell.ShowSettings();

        private async void ExportButton_Click(object sender, RoutedEventArgs e)
        {
            VaultSession session = _shell.Session;
            bool isEncrypted = EncryptedOption.IsChecked == true;

            using (SecureString backupPassword = BackupPasswordInput.SecurePassword)
            using (SecureString confirmation = ConfirmationInput.SecurePassword)
            using (SecureString masterPassword = MasterPasswordInput.SecurePassword)
            {
                string error = isEncrypted ? PasswordPolicy.Validate(backupPassword, confirmation, PasswordPolicy.MinBackupLength) : null;

                if (error == null && masterPassword.Length == 0)
                {
                    error = "Enter the current master password.";
                }

                ErrorText.Text = error ?? string.Empty;

                if (error != null)
                {
                    return;
                }

                string path = ChoosePath(isEncrypted);

                // The vault can be locked while the dialog is open.
                if (path == null || session.IsLocked)
                {
                    return;
                }

                try
                {
                    bool isExported = await _shell.RunBusyAsync(() => TryExport(session, path, isEncrypted, masterPassword, backupPassword));

                    if (session.IsLocked)
                    {
                        return;
                    }

                    if (!isExported)
                    {
                        ErrorText.Text = "The master password is incorrect.";
                        MasterPasswordInput.Clear();
                        MasterPasswordInput.Focus();
                        return;
                    }

                    _shell.ShowSettings();
                    _shell.ShowToast("Accounts exported");
                }
                catch (Exception exception) when (ErrorHelper.IsExpected(exception))
                {
                    ErrorText.Text = ErrorHelper.GetMessage(exception);
                }
            }
        }
    }
}
