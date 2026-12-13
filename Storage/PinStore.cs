using System;
using System.Security;
using Authenticator.Cryptography;

namespace Authenticator.Storage
{
    /// <summary>
    /// Remembers the key of a vault for the current Windows session, encrypted with a key derived from the PIN.
    /// </summary>
    /// <remarks>
    /// The record consists of the number of failed attempts (1 byte), the number of digits of the PIN (1 byte) and an encrypted
    /// container with the vault key. It is never written to a file by this application. Other programs of the same user could
    /// read it and try every PIN, so the PIN protects against casual access to the computer, not against malware or experts.
    /// </remarks>
    internal static class PinStore
    {
        public const int MaxAttempts = 3;

        private const int PrefixSize = 2;

        /// <summary>
        /// Returns how often a PIN can still be entered, or 0 if the master password is required.
        /// </summary>
        public static int GetRemainingAttempts(string vaultPath)
        {
            byte[] record = TryRead(vaultPath);
            return record == null ? 0 : Math.Max(MaxAttempts - record[0], 0);
        }

        /// <summary>
        /// Returns the number of digits of the PIN, or 0 if the master password is required.
        /// </summary>
        public static int GetPinLength(string vaultPath) => TryRead(vaultPath)?[1] ?? 0;

        public static bool TrySave(string vaultPath, PinKey pinKey, ContainerKey vaultKey)
        {
            byte[] exportedKey = vaultKey.Export();

            try
            {
                return TryWrite(vaultPath, 0, pinKey.Length, pinKey.Key.Encrypt(exportedKey));
            }
            finally
            {
                Array.Clear(exportedKey, 0, exportedKey.Length);
            }
        }

        public static void Delete(string vaultPath) => SessionCredential.Delete(GetName(vaultPath));

        /// <summary>
        /// Returns the key of the vault, or <see langword="null"/> if the PIN is incorrect or no longer accepted.
        /// </summary>
        public static ContainerKey TryUnlock(string vaultPath, SecureString pin)
        {
            byte[] record = TryRead(vaultPath);

            if (record == null)
            {
                return null;
            }

            int attempts = record[0] + 1;
            int pinLength = record[1];
            byte[] container = new byte[record.Length - PrefixSize];
            Buffer.BlockCopy(record, PrefixSize, container, 0, container.Length);

            // The attempt is counted before the PIN is checked, so closing the application in between does not give another one.
            if (attempts > MaxAttempts || !TryWrite(vaultPath, attempts, pinLength, container))
            {
                Delete(vaultPath);
                return null;
            }

            try
            {
                ContainerKey vaultKey = Decrypt(container, pin);
                TryWrite(vaultPath, 0, pinLength, container);
                return vaultKey;
            }
            catch (OutOfMemoryException)
            {
                // The PIN could not be checked, so the attempt does not count.
                TryWrite(vaultPath, attempts - 1, pinLength, container);
                throw;
            }
            catch (VaultException exception)
            {
                if (exception.Error != VaultError.IncorrectPassword || attempts == MaxAttempts)
                {
                    Delete(vaultPath);
                }

                return null;
            }
        }

        private static ContainerKey Decrypt(byte[] container, SecureString pin)
        {
            using (ContainerKey pinKey = ContainerKey.Derive(ContainerHeader.Parse(container, ContainerKind.SessionKey), pin))
            {
                byte[] exportedKey = pinKey.Decrypt(container);

                try
                {
                    return ContainerKey.Import(exportedKey, ContainerKind.Vault);
                }
                finally
                {
                    Array.Clear(exportedKey, 0, exportedKey.Length);
                }
            }
        }

        // Returns null if there is no valid record.
        private static byte[] TryRead(string vaultPath)
        {
            byte[] record = SessionCredential.TryRead(GetName(vaultPath));
            bool isValid = record != null && record.Length > PrefixSize && record[1] >= PinKey.MinLength && record[1] <= PinKey.MaxLength;
            return isValid ? record : null;
        }

        private static bool TryWrite(string vaultPath, int attempts, int pinLength, byte[] container)
        {
            byte[] record = new byte[container.Length + PrefixSize];
            record[0] = (byte)attempts;
            record[1] = (byte)pinLength;
            Buffer.BlockCopy(container, 0, record, PrefixSize, container.Length);
            return SessionCredential.TryWrite(GetName(vaultPath), record);
        }

        private static string GetName(string vaultPath) => "Authenticator PIN: " + vaultPath.ToUpperInvariant();
    }
}
