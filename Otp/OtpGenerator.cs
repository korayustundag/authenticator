using System;
using System.Globalization;
using System.Security.Cryptography;

namespace Authenticator.Otp
{
    /// <summary>
    /// Computes one-time passwords (RFC 4226 and RFC 6238).
    /// </summary>
    internal static class OtpGenerator
    {
        private static readonly int[] s_modulus = { 1000000, 10000000, 100000000 };

        /// <summary>
        /// Returns the index of the time step that contains the given Unix time.
        /// </summary>
        public static long GetTimeStep(OtpAccount account, long unixSeconds) => unixSeconds / account.Period;

        public static string Generate(OtpAccount account, long counter)
        {
            byte[] message = new byte[sizeof(long)];

            for (int i = message.Length - 1; i >= 0; i--)
            {
                message[i] = (byte)counter;
                counter >>= 8;
            }

            byte[] hash;

            using (HMAC hmac = CreateHmac(account.Algorithm, account.Secret))
            {
                hash = hmac.ComputeHash(message);
            }

            int offset = hash[hash.Length - 1] & 0x0F;
            int value = ((hash[offset] & 0x7F) << 24)
                | (hash[offset + 1] << 16)
                | (hash[offset + 2] << 8)
                | hash[offset + 3];

            value %= s_modulus[account.Digits - OtpAccount.MinDigits];
            return value.ToString("D" + account.Digits.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
        }

        private static HMAC CreateHmac(OtpAlgorithm algorithm, byte[] secret)
        {
            switch (algorithm)
            {
                case OtpAlgorithm.Sha1:
                    return new HMACSHA1(secret);
                case OtpAlgorithm.Sha256:
                    return new HMACSHA256(secret);
                case OtpAlgorithm.Sha512:
                    return new HMACSHA512(secret);
                default:
                    throw new ArgumentOutOfRangeException(nameof(algorithm));
            }
        }
    }
}
