using System;
using System.Collections.Generic;
using System.IO;
using System.Security;
using System.Text;
using Authenticator.Cryptography;
using Authenticator.Otp;
using Authenticator.Storage;

namespace Authenticator.Transfer
{
    /// <summary>
    /// Converts accounts from and to the formats used to move them between computers and applications.
    /// </summary>
    internal static class AccountTransfer
    {
        private const int MaxFileSize = 64 * 1024 * 1024;

        public static byte[] ReadFile(string path)
        {
            if (new FileInfo(path).Length > MaxFileSize)
            {
                throw new IOException("The file is too large.");
            }

            return File.ReadAllBytes(path);
        }

        public static void WriteEncryptedBackup(string path, IReadOnlyCollection<OtpAccount> accounts, SecureString password)
        {
            byte[] content = AccountSerializer.Serialize(accounts, null, Array.Empty<byte>());

            try
            {
                using (ContainerKey key = ContainerKey.Create(ContainerKind.Backup, password))
                {
                    AtomicFile.WriteAllBytes(path, key.Encrypt(content));
                }
            }
            finally
            {
                Array.Clear(content, 0, content.Length);
            }
        }

        /// <exception cref="VaultException">The password is incorrect or the file is not a readable backup.</exception>
        public static ImportResult ReadEncryptedBackup(byte[] container, SecureString password)
        {
            using (ContainerKey key = ContainerKey.Derive(ContainerHeader.Parse(container, ContainerKind.Backup), password))
            {
                byte[] content = key.Decrypt(container);

                try
                {
                    ImportResult result = new ImportResult();
                    result.Accounts.AddRange(AccountSerializer.Deserialize(content, out _, out _));
                    return result;
                }
                finally
                {
                    Array.Clear(content, 0, content.Length);
                }
            }
        }

        public static void WriteLinks(string path, IEnumerable<OtpAccount> accounts)
        {
            StringBuilder builder = new StringBuilder();

            foreach (OtpAccount account in accounts)
            {
                builder.AppendLine(OtpAuthUri.Format(account));
            }

            byte[] content = Encoding.UTF8.GetBytes(builder.ToString());

            try
            {
                AtomicFile.WriteAllBytes(path, content);
            }
            finally
            {
                Array.Clear(content, 0, content.Length);
                builder.Clear();
            }
        }

        /// <summary>
        /// Reads otpauth:// and otpauth-migration:// links, one per line. Other lines are ignored.
        /// </summary>
        public static ImportResult ReadLinks(string text)
        {
            ImportResult result = new ImportResult();

            foreach (string line in text.Split('\r', '\n'))
            {
                string link = line.Trim();

                if (GoogleMigrationReader.IsMatch(link))
                {
                    GoogleMigrationReader.Read(link, result);
                }
                else if (OtpAuthUri.IsMatch(link))
                {
                    if (OtpAuthUri.TryParse(link, out OtpAccount account))
                    {
                        result.Accounts.Add(account);
                    }
                    else
                    {
                        result.UnsupportedCount++;
                    }
                }
            }

            return result;
        }
    }
}
