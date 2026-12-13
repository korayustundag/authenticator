using System.Linq;
using System.Security;
using Authenticator.Cryptography;
using Authenticator.Storage;

namespace Authenticator.Helpers
{
    internal static class PinPolicy
    {
        /// <summary>
        /// Checks a new PIN. Returns an error message, or <see langword="null"/> if the PIN is acceptable.
        /// </summary>
        public static string Validate(SecureString pin, SecureString confirmation)
        {
            using (SensitiveBuffer buffer = SensitiveBuffer.FromSecureString(pin))
            {
                byte[] digits = buffer.Bytes;

                if (digits.Length < PinKey.MinLength || digits.Length > PinKey.MaxLength || !digits.All(digit => digit >= '0' && digit <= '9'))
                {
                    return $"The PIN must consist of {PinKey.MinLength} to {PinKey.MaxLength} digits.";
                }

                if (IsSequence(digits, 0) || IsSequence(digits, 1) || IsSequence(digits, -1))
                {
                    return "This PIN is too easy to guess.";
                }
            }

            return CryptographicHelper.AreEqual(pin, confirmation) ? null : "The PINs do not match.";
        }

        // Recognizes PINs such as 1111, 1234 and 654321.
        private static bool IsSequence(byte[] digits, int step)
        {
            for (int i = 1; i < digits.Length; i++)
            {
                if (digits[i] - digits[i - 1] != step)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
