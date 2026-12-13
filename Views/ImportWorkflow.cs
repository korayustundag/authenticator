using System;
using System.Collections.Generic;
using System.Security;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using Authenticator.Cryptography;
using Authenticator.Helpers;
using Authenticator.Qr;
using Authenticator.Storage;
using Authenticator.Transfer;
using Microsoft.Win32;

namespace Authenticator.Views
{
    /// <summary>
    /// Guides the user through an import.
    /// </summary>
    internal sealed class ImportWorkflow
    {
        private const string FileFilter =
            "All supported files|*.authbackup;*.txt;*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff"
            + "|Encrypted backup (*.authbackup)|*.authbackup"
            + "|Text file with otpauth links (*.txt)|*.txt"
            + "|QR code image|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff"
            + "|All files|*.*";

        private readonly IShell _shell;
        private readonly VaultSession _session;

        public ImportWorkflow(IShell shell)
        {
            _shell = shell;
            _session = shell.Session;
        }

        /// <summary>
        /// Lets the user choose a file and imports it. The format is recognized by the content.
        /// </summary>
        public async Task ImportFileAsync()
        {
            OpenFileDialog dialog = new OpenFileDialog { Title = "Import accounts", Filter = FileFilter };

            // The vault can be locked while the dialog is open.
            if (dialog.ShowDialog(Application.Current.MainWindow) != true || _session.IsLocked)
            {
                return;
            }

            try
            {
                byte[] data = AccountTransfer.ReadFile(dialog.FileName);

                ImportResult result = ContainerHeader.HasMagic(data)
                    ? await ReadBackupAsync(data)
                    : await _shell.RunBusyAsync(() => ReadUnencrypted(data));

                if (result != null && !_session.IsLocked)
                {
                    await ImportAsync(result);
                }
            }
            catch (Exception exception) when (ErrorHelper.IsExpected(exception))
            {
                await _shell.ShowMessageAsync("Import failed", ErrorHelper.GetMessage(exception));
            }
        }

        /// <summary>
        /// Adds the accounts to the vault and shows a summary.
        /// </summary>
        public async Task ImportAsync(ImportResult result)
        {
            if (result.IsEmpty)
            {
                await _shell.ShowMessageAsync("No accounts found", "The file or QR code does not contain any accounts.");
                return;
            }

            int addedCount = 0;

            if (!await _shell.TryChangeAsync(() => addedCount = _session.Add(result.Accounts)))
            {
                return;
            }

            _shell.ShowAccounts();
            await _shell.ShowMessageAsync("Import complete", GetSummary(result, addedCount));
        }

        private static ImportResult ReadUnencrypted(byte[] data)
        {
            LuminanceImage image = ImageLoader.TryLoad(data);

            if (image == null)
            {
                return AccountTransfer.ReadLinks(Encoding.UTF8.GetString(data));
            }

            IReadOnlyList<string> texts = QrCodeReader.Read(image);
            return AccountTransfer.ReadLinks(string.Join("\n", texts));
        }

        private static string GetSummary(ImportResult result, int addedCount)
        {
            StringBuilder summary = new StringBuilder();
            summary.Append(addedCount == 1 ? "1 account was imported." : $"{addedCount} accounts were imported.");
            int duplicateCount = result.Accounts.Count - addedCount;

            if (duplicateCount > 0)
            {
                summary.Append(duplicateCount == 1
                    ? "\n1 account was skipped because it already exists."
                    : $"\n{duplicateCount} accounts were skipped because they already exist.");
            }

            if (result.UnsupportedCount > 0)
            {
                summary.Append(result.UnsupportedCount == 1
                    ? "\n1 entry was skipped because it is not valid or not supported."
                    : $"\n{result.UnsupportedCount} entries were skipped because they are not valid or not supported.");
            }

            if (result.BatchSize > result.BatchesRead)
            {
                summary.Append($"\n\nThis export consists of {result.BatchSize} QR codes. Import the remaining ones as well.");
            }

            return summary.ToString();
        }

        // Returns null if the user cancels.
        private async Task<ImportResult> ReadBackupAsync(byte[] data)
        {
            // Reports a damaged or unsuitable file before asking for the password.
            ContainerHeader.Parse(data, ContainerKind.Backup);
            string error = null;

            while (true)
            {
                using (SecureString password = await _shell.PromptPasswordAsync(
                    "Encrypted backup", "Enter the password that was chosen when the backup was exported.", error))
                {
                    if (password == null || _session.IsLocked)
                    {
                        return null;
                    }

                    try
                    {
                        return await _shell.RunBusyAsync(() => AccountTransfer.ReadEncryptedBackup(data, password));
                    }
                    catch (VaultException exception) when (exception.Error == VaultError.IncorrectPassword)
                    {
                        error = exception.Message;
                    }
                }
            }
        }
    }
}
