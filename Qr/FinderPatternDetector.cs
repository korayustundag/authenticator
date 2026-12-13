using System;
using System.Collections.Generic;

namespace Authenticator.Qr
{
    /// <summary>
    /// Finds the corner squares of QR codes by looking for runs of black and white pixels with the ratio 1:1:3:1:1.
    /// </summary>
    internal static class FinderPatternDetector
    {
        private const int RowStep = 2;
        private const int RunCount = 5;
        private const int ModulesAcross = 7;
        private const int MaxPatterns = 80;

        /// <summary>
        /// Returns groups of three patterns that could form a QR code, the most plausible first.
        /// </summary>
        public static List<FinderTriple> FindTriples(BinaryImage image)
        {
            List<FinderPattern> patterns = FindPatterns(image);
            List<FinderTriple> triples = new List<FinderTriple>();

            if (patterns.Count > MaxPatterns)
            {
                patterns.Sort((left, right) => right.Count.CompareTo(left.Count));
                patterns.RemoveRange(MaxPatterns, patterns.Count - MaxPatterns);
            }

            for (int i = 0; i < patterns.Count - 2; i++)
            {
                for (int j = i + 1; j < patterns.Count - 1; j++)
                {
                    for (int k = j + 1; k < patterns.Count; k++)
                    {
                        FinderTriple triple = FinderTriple.TryCreate(patterns[i], patterns[j], patterns[k]);

                        if (triple != null)
                        {
                            triples.Add(triple);
                        }
                    }
                }
            }

            triples.Sort((left, right) => left.Deviation.CompareTo(right.Deviation));
            return triples;
        }

        private static List<FinderPattern> FindPatterns(BinaryImage image)
        {
            List<FinderPattern> patterns = new List<FinderPattern>();
            int[] runs = new int[RunCount];

            for (int y = 0; y < image.Height; y += RowStep)
            {
                ScanRow(image, y, runs, patterns);
            }

            return patterns;
        }

        private static void ScanRow(BinaryImage image, int y, int[] runs, List<FinderPattern> patterns)
        {
            Array.Clear(runs, 0, RunCount);

            // The runs at even indexes are black.
            int index = 0;

            // The position after the last pixel is white, which completes a pattern at the right edge.
            for (int x = 0; x <= image.Width; x++)
            {
                bool isBlack = image.IsBlack(x, y);

                if (isBlack == ((index & 1) == 0))
                {
                    runs[index]++;
                }
                else if (index < RunCount - 1)
                {
                    index++;
                    runs[index]++;
                }
                else
                {
                    if (HasFinderRatio(runs))
                    {
                        AddPattern(image, x, y, runs, patterns);
                    }

                    runs[0] = runs[2];
                    runs[1] = runs[3];
                    runs[2] = runs[4];
                    runs[3] = 1;
                    runs[4] = 0;
                    index = 3;
                }
            }
        }

        private static bool HasFinderRatio(int[] runs)
        {
            int total = runs[0] + runs[1] + runs[2] + runs[3] + runs[4];

            if (total < ModulesAcross)
            {
                return false;
            }

            double moduleSize = total / (double)ModulesAcross;
            double tolerance = moduleSize / 2;

            return Math.Abs(moduleSize - runs[0]) < tolerance
                && Math.Abs(moduleSize - runs[1]) < tolerance
                && Math.Abs((3 * moduleSize) - runs[2]) < 3 * tolerance
                && Math.Abs(moduleSize - runs[3]) < tolerance
                && Math.Abs(moduleSize - runs[4]) < tolerance;
        }

        private static void AddPattern(BinaryImage image, int endX, int y, int[] runs, List<FinderPattern> patterns)
        {
            double centerX = endX - runs[4] - runs[3] - (runs[2] / 2.0);

            if (!TryCrossCheck(image, (int)centerX, y, 0, 1, runs[2], out double centerY, out double verticalSize)
                || !TryCrossCheck(image, (int)centerX, (int)centerY, 1, 0, runs[2], out centerX, out double horizontalSize))
            {
                return;
            }

            PointD center = new PointD(centerX, centerY);
            double moduleSize = (horizontalSize + verticalSize) / 2;

            for (int i = 0; i < patterns.Count; i++)
            {
                FinderPattern pattern = patterns[i];

                if (Math.Abs(pattern.Center.X - centerX) <= moduleSize
                    && Math.Abs(pattern.Center.Y - centerY) <= moduleSize
                    && Math.Abs(pattern.ModuleSize - moduleSize) <= Math.Max(1, moduleSize / 2))
                {
                    int count = pattern.Count + 1;

                    patterns[i] = new FinderPattern(
                        ((pattern.Center * pattern.Count) + center) * (1.0 / count),
                        ((pattern.ModuleSize * pattern.Count) + moduleSize) / count,
                        count);

                    return;
                }
            }

            patterns.Add(new FinderPattern(center, moduleSize, 1));
        }

        /// <summary>
        /// Checks the ratio along a line through a point in the middle of the pattern.
        /// </summary>
        private static bool TryCrossCheck(
            BinaryImage image,
            int x,
            int y,
            int stepX,
            int stepY,
            int expectedCenterRun,
            out double center,
            out double moduleSize)
        {
            center = 0;
            moduleSize = 0;
            int maxRun = (2 * expectedCenterRun) + 2;

            int before = CountRun(image, x, y, -stepX, -stepY, true, maxRun);
            int after = CountRun(image, x + stepX, y + stepY, stepX, stepY, true, maxRun);

            if (before == 0)
            {
                return false;
            }

            int[] runs = new int[RunCount];
            runs[2] = before + after;

            int position = before;
            runs[1] = CountRun(image, x - (position * stepX), y - (position * stepY), -stepX, -stepY, false, maxRun);
            position += runs[1];
            runs[0] = CountRun(image, x - (position * stepX), y - (position * stepY), -stepX, -stepY, true, maxRun);

            position = after + 1;
            runs[3] = CountRun(image, x + (position * stepX), y + (position * stepY), stepX, stepY, false, maxRun);
            position += runs[3];
            runs[4] = CountRun(image, x + (position * stepX), y + (position * stepY), stepX, stepY, true, maxRun);

            if (!HasFinderRatio(runs))
            {
                return false;
            }

            center = (stepX != 0 ? x : y) + 1 + after - (runs[2] / 2.0);
            moduleSize = (runs[0] + runs[1] + runs[2] + runs[3] + runs[4]) / (double)ModulesAcross;
            return true;
        }

        private static int CountRun(BinaryImage image, int x, int y, int stepX, int stepY, bool isBlack, int maxRun)
        {
            int count = 0;

            while (count <= maxRun
                && x >= 0
                && y >= 0
                && x < image.Width
                && y < image.Height
                && image.IsBlack(x, y) == isBlack)
            {
                count++;
                x += stepX;
                y += stepY;
            }

            return count;
        }
    }
}
