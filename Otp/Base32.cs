using System.Text;

namespace Authenticator.Otp
{
    /// <summary>
    /// Base32 (RFC 4648), the customary text form of secret keys.
    /// </summary>
    internal static class Base32
    {
        private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        private const int BitsPerCharacter = 5;

        public static string Encode(byte[] data)
        {
            StringBuilder builder = new StringBuilder(((data.Length * 8) + BitsPerCharacter - 1) / BitsPerCharacter);
            int buffer = 0;
            int bitCount = 0;

            foreach (byte value in data)
            {
                buffer = (buffer << 8) | value;
                bitCount += 8;

                while (bitCount >= BitsPerCharacter)
                {
                    bitCount -= BitsPerCharacter;
                    builder.Append(Alphabet[(buffer >> bitCount) & 0x1F]);
                }

                buffer &= 0xFF;
            }

            if (bitCount > 0)
            {
                builder.Append(Alphabet[(buffer << (BitsPerCharacter - bitCount)) & 0x1F]);
            }

            return builder.ToString();
        }

        /// <summary>
        /// Decodes a secret key. Lowercase letters, spaces, hyphens and padding are accepted.
        /// </summary>
        public static bool TryDecode(string text, out byte[] data)
        {
            data = null;
            int characterCount = 0;

            foreach (char c in text)
            {
                if (IsIgnored(c))
                {
                    continue;
                }

                if (GetValue(c) < 0)
                {
                    return false;
                }

                characterCount++;
            }

            byte[] result = new byte[characterCount * BitsPerCharacter / 8];

            if (result.Length == 0)
            {
                return false;
            }

            int buffer = 0;
            int bitCount = 0;
            int index = 0;

            foreach (char c in text)
            {
                if (IsIgnored(c))
                {
                    continue;
                }

                buffer = ((buffer << BitsPerCharacter) | GetValue(c)) & 0xFFF;
                bitCount += BitsPerCharacter;

                if (bitCount >= 8)
                {
                    bitCount -= 8;
                    result[index++] = (byte)(buffer >> bitCount);
                }
            }

            data = result;
            return true;
        }

        private static bool IsIgnored(char c) => c == '-' || c == '=' || char.IsWhiteSpace(c);

        private static int GetValue(char c)
        {
            if (c >= 'A' && c <= 'Z')
            {
                return c - 'A';
            }

            if (c >= 'a' && c <= 'z')
            {
                return c - 'a';
            }

            return c >= '2' && c <= '7' ? c - '2' + 26 : -1;
        }
    }
}
