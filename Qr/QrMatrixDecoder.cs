using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Authenticator.Qr
{
    /// <summary>
    /// Extracts the text from the modules of a QR code (ISO/IEC 18004).
    /// </summary>
    internal static class QrMatrixDecoder
    {
        private const int FormatMask = 0x5412;
        private const int FormatGenerator = 0x537;
        private const int FormatBitCount = 15;
        private const int MaxFormatErrors = 3;
        private const string AlphanumericCharacters = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ $%*+-./:";

        // The level identifiers 0 to 3 stand for M, L, H and Q.
        private static readonly int[] s_levels = { 1, 0, 3, 2 };

        private static readonly Encoding s_strictUtf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

        /// <summary>
        /// Returns the text of the code, or <see langword="null"/> if it cannot be read.
        /// </summary>
        public static string TryDecode(QrMatrix matrix)
        {
            if (!TryReadFormat(matrix, out int level, out int maskPattern))
            {
                return null;
            }

            int version = QrVersion.GetVersion(matrix.Size);
            byte[] codewords = ReadCodewords(matrix, QrVersion.CreateFunctionMask(version), maskPattern);
            byte[] data = TryCorrectErrors(codewords, version, level);
            return data == null ? null : TryReadText(data, version);
        }

        private static bool TryReadFormat(QrMatrix matrix, out int level, out int maskPattern)
        {
            int size = matrix.Size;
            int first = 0;
            int second = 0;

            for (int i = 0; i < FormatBitCount; i++)
            {
                bool firstBit;

                if (i < 6)
                {
                    firstBit = matrix[8, i];
                }
                else if (i < 8)
                {
                    firstBit = matrix[8, i + 1];
                }
                else if (i == 8)
                {
                    firstBit = matrix[7, 8];
                }
                else
                {
                    firstBit = matrix[14 - i, 8];
                }

                bool secondBit = i < 8 ? matrix[size - 1 - i, 8] : matrix[8, size - FormatBitCount + i];
                first |= firstBit ? 1 << i : 0;
                second |= secondBit ? 1 << i : 0;
            }

            int fewestErrors = int.MaxValue;
            int bestFormat = 0;

            for (int format = 0; format < 32; format++)
            {
                int codeword = GetFormatCodeword(format);
                int errors = Math.Min(CountBits(codeword ^ first), CountBits(codeword ^ second));

                if (errors < fewestErrors)
                {
                    fewestErrors = errors;
                    bestFormat = format;
                }
            }

            level = s_levels[bestFormat >> 3];
            maskPattern = bestFormat & 7;
            return fewestErrors <= MaxFormatErrors;
        }

        private static int GetFormatCodeword(int format)
        {
            int remainder = format;

            for (int i = 0; i < 10; i++)
            {
                remainder = (remainder << 1) ^ ((remainder >> 9) * FormatGenerator);
            }

            return ((format << 10) | remainder) ^ FormatMask;
        }

        private static int CountBits(int value)
        {
            int count = 0;

            while (value != 0)
            {
                value &= value - 1;
                count++;
            }

            return count;
        }

        // Data runs in two-module-wide columns from the bottom right to the left, alternating between upwards and downwards.
        private static byte[] ReadCodewords(QrMatrix matrix, QrMatrix functionMask, int maskPattern)
        {
            int size = matrix.Size;
            List<byte> codewords = new List<byte>();
            int current = 0;
            int bitCount = 0;
            bool isUpward = true;

            for (int right = size - 1; right > 0; right -= 2)
            {
                // The vertical timing pattern is skipped.
                if (right == 6)
                {
                    right--;
                }

                for (int i = 0; i < size; i++)
                {
                    int y = isUpward ? size - 1 - i : i;

                    for (int x = right; x > right - 2; x--)
                    {
                        if (functionMask[x, y])
                        {
                            continue;
                        }

                        bool bit = matrix[x, y] ^ IsMasked(maskPattern, x, y);
                        current = (current << 1) | (bit ? 1 : 0);

                        if (++bitCount == 8)
                        {
                            codewords.Add((byte)current);
                            current = 0;
                            bitCount = 0;
                        }
                    }
                }

                isUpward = !isUpward;
            }

            return codewords.ToArray();
        }

        private static bool IsMasked(int maskPattern, int x, int y)
        {
            switch (maskPattern)
            {
                case 0:
                    return (x + y) % 2 == 0;
                case 1:
                    return y % 2 == 0;
                case 2:
                    return x % 3 == 0;
                case 3:
                    return (x + y) % 3 == 0;
                case 4:
                    return ((x / 3) + (y / 2)) % 2 == 0;
                case 5:
                    return (x * y % 2) + (x * y % 3) == 0;
                case 6:
                    return ((x * y % 2) + (x * y % 3)) % 2 == 0;
                default:
                    return (((x + y) % 2) + (x * y % 3)) % 2 == 0;
            }
        }

        private static byte[] TryCorrectErrors(byte[] codewords, int version, int level)
        {
            int blockCount = QrVersion.GetBlockCount(version, level);
            int errorCodewordCount = QrVersion.GetErrorCodewordsPerBlock(version, level);
            int shortBlockLength = codewords.Length / blockCount;
            int shortBlockCount = blockCount - (codewords.Length % blockCount);
            int shortDataLength = shortBlockLength - errorCodewordCount;

            byte[][] blocks = new byte[blockCount][];

            for (int i = 0; i < blockCount; i++)
            {
                blocks[i] = new byte[shortBlockLength + (i < shortBlockCount ? 0 : 1)];
            }

            // The codewords of the blocks are interleaved. Long blocks have one more data codeword than short blocks.
            int index = 0;

            for (int i = 0; i <= shortDataLength; i++)
            {
                for (int j = i < shortDataLength ? 0 : shortBlockCount; j < blockCount; j++)
                {
                    blocks[j][i] = codewords[index++];
                }
            }

            for (int i = 0; i < errorCodewordCount; i++)
            {
                foreach (byte[] block in blocks)
                {
                    block[block.Length - errorCodewordCount + i] = codewords[index++];
                }
            }

            using (MemoryStream data = new MemoryStream(codewords.Length))
            {
                foreach (byte[] block in blocks)
                {
                    if (!ReedSolomonDecoder.TryCorrect(block, errorCodewordCount))
                    {
                        return null;
                    }

                    data.Write(block, 0, block.Length - errorCodewordCount);
                }

                return data.ToArray();
            }
        }

        private static string TryReadText(byte[] data, int version)
        {
            BitReader reader = new BitReader(data);

            // Versions are divided into three groups with different lengths of the character counts.
            int group = version < 10 ? 0 : version < 27 ? 1 : 2;

            using (MemoryStream text = new MemoryStream())
            {
                while (reader.Available >= 4)
                {
                    int mode = reader.Read(4);

                    if (mode == 0)
                    {
                        break;
                    }

                    bool isValid;

                    switch (mode)
                    {
                        case 1:
                            isValid = TryReadNumeric(reader, 10 + (2 * group), text);
                            break;
                        case 2:
                            isValid = TryReadAlphanumeric(reader, 9 + (2 * group), text);
                            break;
                        case 3:
                            // Structured append: position and parity are not needed.
                            isValid = reader.Read(16) >= 0;
                            break;
                        case 4:
                            isValid = TryReadBytes(reader, group == 0 ? 8 : 16, text);
                            break;
                        case 7:
                            isValid = TrySkipCharacterSet(reader);
                            break;
                        default:
                            // Kanji and FNC1 do not occur in links.
                            isValid = false;
                            break;
                    }

                    if (!isValid)
                    {
                        return null;
                    }
                }

                byte[] bytes = text.ToArray();

                try
                {
                    return s_strictUtf8.GetString(bytes);
                }
                catch (DecoderFallbackException)
                {
                    return Encoding.GetEncoding("iso-8859-1").GetString(bytes);
                }
            }
        }

        private static bool TryReadNumeric(BitReader reader, int countBits, MemoryStream text)
        {
            int count = reader.Read(countBits);

            while (count > 0)
            {
                int digits = Math.Min(count, 3);
                int value = reader.Read((digits * 3) + 1);

                if (value < 0)
                {
                    return false;
                }

                string group = value.ToString("D" + digits.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
                text.Write(Encoding.ASCII.GetBytes(group), 0, group.Length);
                count -= digits;
            }

            return count == 0;
        }

        private static bool TryReadAlphanumeric(BitReader reader, int countBits, MemoryStream text)
        {
            int count = reader.Read(countBits);

            while (count > 0)
            {
                bool isPair = count > 1;
                int value = reader.Read(isPair ? 11 : 6);
                int first = isPair ? value / AlphanumericCharacters.Length : 0;

                if (value < 0 || first >= AlphanumericCharacters.Length || (!isPair && value >= AlphanumericCharacters.Length))
                {
                    return false;
                }

                if (isPair)
                {
                    text.WriteByte((byte)AlphanumericCharacters[first]);
                }

                text.WriteByte((byte)AlphanumericCharacters[value % AlphanumericCharacters.Length]);
                count -= isPair ? 2 : 1;
            }

            return count == 0;
        }

        private static bool TryReadBytes(BitReader reader, int countBits, MemoryStream text)
        {
            int count = reader.Read(countBits);

            if (count < 0 || count * 8 > reader.Available)
            {
                return false;
            }

            for (int i = 0; i < count; i++)
            {
                text.WriteByte((byte)reader.Read(8));
            }

            return true;
        }

        private static bool TrySkipCharacterSet(BitReader reader)
        {
            int first = reader.Read(8);

            if (first < 0x80)
            {
                return first >= 0;
            }

            return reader.Read(first < 0xC0 ? 8 : 16) >= 0;
        }

        private sealed class BitReader
        {
            private readonly byte[] _data;
            private int _position;

            public BitReader(byte[] data)
            {
                _data = data;
            }

            public int Available => (_data.Length * 8) - _position;

            /// <summary>
            /// Returns the next bits, or -1 if there are not enough.
            /// </summary>
            public int Read(int count)
            {
                if (count > Available)
                {
                    return -1;
                }

                int value = 0;

                for (int i = 0; i < count; i++)
                {
                    value = (value << 1) | ((_data[_position >> 3] >> (7 - (_position & 7))) & 1);
                    _position++;
                }

                return value;
            }
        }
    }
}
