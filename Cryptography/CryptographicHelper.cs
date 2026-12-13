using System.Runtime.CompilerServices;
using System.Security;
using System.Security.Cryptography;

namespace Authenticator.Cryptography
{
    internal static class CryptographicHelper
    {
        public static byte[] GetRandomBytes(int count)
        {
            byte[] bytes = new byte[count];

            using (RandomNumberGenerator generator = RandomNumberGenerator.Create())
            {
                generator.GetBytes(bytes);
            }

            return bytes;
        }

        /// <summary>
        /// Compares two byte ranges in a time that does not depend on their content.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.NoOptimization)]
        public static bool FixedTimeEquals(byte[] left, int leftOffset, byte[] right, int rightOffset, int count)
        {
            int difference = 0;

            for (int i = 0; i < count; i++)
            {
                difference |= left[leftOffset + i] ^ right[rightOffset + i];
            }

            return difference == 0;
        }

        public static bool AreEqual(SecureString left, SecureString right)
        {
            using (SensitiveBuffer leftBytes = SensitiveBuffer.FromSecureString(left))
            using (SensitiveBuffer rightBytes = SensitiveBuffer.FromSecureString(right))
            {
                return leftBytes.Bytes.Length == rightBytes.Bytes.Length
                    && FixedTimeEquals(leftBytes.Bytes, 0, rightBytes.Bytes, 0, leftBytes.Bytes.Length);
            }
        }
    }
}
