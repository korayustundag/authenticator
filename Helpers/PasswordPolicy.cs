using System.Security;
using Authenticator.Cryptography;

namespace Authenticator.Helpers
{
    internal static class PasswordPolicy
    {
        public const int MinMasterLength = 8;

        /// <summary>
        /// Backups are not bound to the Windows account, so the password is their only protection.
        /// </summary>
        public const int MinBackupLength = 12;

        /// <summary>
        /// Checks a new password. Returns an error message, or <see langword="null"/> if the password is acceptable.
        /// </summary>
        public static string Validate(SecureString password, SecureString confirmation, int minLength)
        {
            if (password.Length < minLength)
            {
                return $"Use at least {minLength} characters.";
            }

            return CryptographicHelper.AreEqual(password, confirmation) ? null : "The passwords do not match.";
        }
    }
}
