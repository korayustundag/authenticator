using System.Collections.Generic;

namespace Authenticator.Qr
{
    /// <summary>
    /// Finds and decodes the QR codes in an image.
    /// </summary>
    internal static class QrCodeReader
    {
        private const int MaxAttempts = 400;
        private const int MinHalvedSize = 400;

        /// <summary>
        /// Returns the distinct texts of all QR codes in the image.
        /// </summary>
        public static IReadOnlyList<string> Read(LuminanceImage image)
        {
            List<string> texts = new List<string>();
            ReadAtScale(image, texts);

            if (texts.Count == 0 && image.Width >= MinHalvedSize && image.Height >= MinHalvedSize)
            {
                ReadAtScale(image.Halve(), texts);
            }

            return texts;
        }

        private static void ReadAtScale(LuminanceImage image, List<string> texts)
        {
            ReadWithInversion(BinaryImage.FromGlobalThreshold(image), texts);

            if (texts.Count == 0)
            {
                BinaryImage binary = BinaryImage.FromLocalThreshold(image);

                if (binary != null)
                {
                    ReadWithInversion(binary, texts);
                }
            }
        }

        private static void ReadWithInversion(BinaryImage image, List<string> texts)
        {
            ReadAll(image, texts);

            if (texts.Count == 0)
            {
                image.Invert();
                ReadAll(image, texts);
            }
        }

        private static void ReadAll(BinaryImage image, List<string> texts)
        {
            HashSet<FinderPattern> usedPatterns = new HashSet<FinderPattern>();
            int attempts = 0;

            foreach (FinderTriple triple in FinderPatternDetector.FindTriples(image))
            {
                if (usedPatterns.Contains(triple.TopLeft)
                    || usedPatterns.Contains(triple.TopRight)
                    || usedPatterns.Contains(triple.BottomLeft))
                {
                    continue;
                }

                if (++attempts > MaxAttempts)
                {
                    return;
                }

                foreach (QrMatrix matrix in GridSampler.Sample(image, triple))
                {
                    string text = QrMatrixDecoder.TryDecode(matrix);

                    if (text == null)
                    {
                        continue;
                    }

                    usedPatterns.Add(triple.TopLeft);
                    usedPatterns.Add(triple.TopRight);
                    usedPatterns.Add(triple.BottomLeft);

                    if (!texts.Contains(text))
                    {
                        texts.Add(text);
                    }

                    break;
                }
            }
        }
    }
}
