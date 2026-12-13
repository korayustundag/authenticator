namespace Authenticator.Qr
{
    /// <summary>
    /// The properties of the 40 QR code sizes (ISO/IEC 18004).
    /// </summary>
    internal static class QrVersion
    {
        public const int MinVersion = 1;
        public const int MaxVersion = 40;

        private const int FirstVersionWithVersionInformation = 7;

        // Indexed by error correction level (L, M, Q, H) and version - 1.
        private static readonly byte[][] s_errorCodewordsPerBlock =
        {
            new byte[] { 7, 10, 15, 20, 26, 18, 20, 24, 30, 18, 20, 24, 26, 30, 22, 24, 28, 30, 28, 28, 28, 28, 30, 30, 26, 28, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30 },
            new byte[] { 10, 16, 26, 18, 24, 16, 18, 22, 22, 26, 30, 22, 22, 24, 24, 28, 28, 26, 26, 26, 26, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28 },
            new byte[] { 13, 22, 18, 26, 18, 24, 18, 22, 20, 24, 28, 26, 24, 20, 30, 24, 28, 28, 26, 30, 28, 30, 30, 30, 30, 28, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30 },
            new byte[] { 17, 28, 22, 16, 22, 28, 26, 26, 24, 28, 24, 28, 22, 24, 24, 30, 28, 28, 26, 28, 30, 24, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30 }
        };

        private static readonly byte[][] s_blockCounts =
        {
            new byte[] { 1, 1, 1, 1, 1, 2, 2, 2, 2, 4, 4, 4, 4, 4, 6, 6, 6, 6, 7, 8, 8, 9, 9, 10, 12, 12, 12, 13, 14, 15, 16, 17, 18, 19, 19, 20, 21, 22, 24, 25 },
            new byte[] { 1, 1, 1, 2, 2, 4, 4, 4, 5, 5, 5, 8, 9, 9, 10, 10, 11, 13, 14, 16, 17, 17, 18, 20, 21, 23, 25, 26, 28, 29, 31, 33, 35, 37, 38, 40, 43, 45, 47, 49 },
            new byte[] { 1, 1, 2, 2, 4, 4, 6, 6, 8, 8, 8, 10, 12, 16, 12, 17, 16, 18, 21, 20, 23, 23, 25, 27, 29, 34, 34, 35, 38, 40, 43, 45, 48, 51, 53, 56, 59, 62, 65, 68 },
            new byte[] { 1, 1, 2, 4, 4, 4, 5, 6, 8, 8, 11, 11, 16, 16, 18, 16, 19, 21, 25, 25, 25, 34, 30, 32, 35, 37, 40, 42, 45, 48, 51, 54, 57, 60, 63, 66, 70, 74, 77, 81 }
        };

        public static int GetSize(int version) => (4 * version) + 17;

        public static int GetVersion(int size) => (size - 17) / 4;

        public static int GetErrorCodewordsPerBlock(int version, int level) => s_errorCodewordsPerBlock[level][version - 1];

        public static int GetBlockCount(int version, int level) => s_blockCounts[level][version - 1];

        /// <summary>
        /// Marks the modules that do not contain data.
        /// </summary>
        public static QrMatrix CreateFunctionMask(int version)
        {
            int size = GetSize(version);
            QrMatrix mask = new QrMatrix(size);

            // Finder patterns with their separators and the format information.
            mask.Fill(0, 0, 9, 9);
            mask.Fill(size - 8, 0, 8, 9);
            mask.Fill(0, size - 8, 9, 8);

            // Timing patterns.
            mask.Fill(6, 0, 1, size);
            mask.Fill(0, 6, size, 1);

            int[] positions = GetAlignmentPositions(version);
            int last = positions.Length - 1;

            for (int i = 0; i < positions.Length; i++)
            {
                for (int j = 0; j < positions.Length; j++)
                {
                    bool isFinderCorner = (i == 0 && j == 0) || (i == 0 && j == last) || (i == last && j == 0);

                    if (!isFinderCorner)
                    {
                        mask.Fill(positions[i] - 2, positions[j] - 2, 5, 5);
                    }
                }
            }

            if (version >= FirstVersionWithVersionInformation)
            {
                mask.Fill(size - 11, 0, 3, 6);
                mask.Fill(0, size - 11, 6, 3);
            }

            return mask;
        }

        private static int[] GetAlignmentPositions(int version)
        {
            if (version == 1)
            {
                return new int[0];
            }

            int count = (version / 7) + 2;

            // Version 32 is the only one that does not follow the rule.
            int step = version == 32 ? 26 : ((version * 4) + (count * 2) + 1) / ((count * 2) - 2) * 2;
            int[] positions = new int[count];
            positions[0] = 6;

            for (int i = count - 1, position = GetSize(version) - 7; i > 0; i--, position -= step)
            {
                positions[i] = position;
            }

            return positions;
        }
    }
}
