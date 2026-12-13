using System;
using System.Collections.Generic;

namespace Authenticator.Qr
{
    /// <summary>
    /// Reads the modules of a QR code from an image, given the positions of its finder patterns.
    /// </summary>
    internal static class GridSampler
    {
        private const double FinderCenter = 3.5;
        private const int FinderSize = 7;
        private const int TimingPosition = 6;
        private const double MaxTimingErrors = 0.25;
        private const double AlignmentSearchRadius = 4;
        private const int AlignmentModuleCount = 25;
        private const int MaxAlignmentErrors = 2;

        // Measuring errors add up over the width of large codes, so neighboring versions are tried as well.
        private static readonly int[] s_versionOffsets = { 0, 1, -1, 2, -2 };

        /// <summary>
        /// Returns the grids that the three patterns could stand for, the most plausible first.
        /// </summary>
        public static IEnumerable<QrMatrix> Sample(BinaryImage image, FinderTriple triple)
        {
            PointD topLeft = triple.TopLeft.Center;
            PointD topRight = triple.TopRight.Center;
            PointD bottomLeft = triple.BottomLeft.Center;

            double moduleSize = GetModuleSize(image, triple);
            double side = ((topRight - topLeft).Length + (bottomLeft - topLeft).Length) / 2;
            int estimatedVersion = (int)Math.Round(((side / moduleSize) + FinderSize - 17) / 4);

            foreach (int offset in s_versionOffsets)
            {
                int version = estimatedVersion + offset;

                if (version < QrVersion.MinVersion || version > QrVersion.MaxVersion)
                {
                    continue;
                }

                int size = QrVersion.GetSize(version);

                if (version > 1 && TryFindAlignmentPattern(image, topLeft, topRight, bottomLeft, size, out PointD alignment))
                {
                    QrMatrix matrix = TrySample(image, topLeft, topRight, bottomLeft, alignment, size - FinderCenter - 3, size);

                    if (matrix != null)
                    {
                        yield return matrix;
                    }
                }

                QrMatrix affine = TrySample(
                    image, topLeft, topRight, bottomLeft, topRight + bottomLeft - topLeft, size - FinderCenter, size);

                if (affine != null)
                {
                    yield return affine;
                }
            }
        }

        private static QrMatrix TrySample(
            BinaryImage image,
            PointD topLeft,
            PointD topRight,
            PointD bottomLeft,
            PointD bottomRight,
            double bottomRightPosition,
            int size)
        {
            double far = size - FinderCenter;

            PerspectiveTransform transform = PerspectiveTransform.TryCreate(
                new[]
                {
                    new PointD(FinderCenter, FinderCenter),
                    new PointD(far, FinderCenter),
                    new PointD(FinderCenter, far),
                    new PointD(bottomRightPosition, bottomRightPosition)
                },
                new[] { topLeft, topRight, bottomLeft, bottomRight });

            if (transform == null || !HasTimingPatterns(image, transform, size))
            {
                return null;
            }

            QrMatrix matrix = new QrMatrix(size);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    matrix[x, y] = image.IsBlack(transform.Map(x + 0.5, y + 0.5));
                }
            }

            return matrix;
        }

        // The alternating lines between the finder patterns reveal a wrong size or a false detection early.
        private static bool HasTimingPatterns(BinaryImage image, PerspectiveTransform transform, int size)
        {
            int errors = 0;
            int start = FinderSize + 1;
            int end = size - FinderSize - 1;

            for (int i = start; i < end; i++)
            {
                bool expected = (i & 1) == 0;

                if (image.IsBlack(transform.Map(i + 0.5, TimingPosition + 0.5)) != expected)
                {
                    errors++;
                }

                if (image.IsBlack(transform.Map(TimingPosition + 0.5, i + 0.5)) != expected)
                {
                    errors++;
                }
            }

            return errors <= 2 * (end - start) * MaxTimingErrors;
        }

        private static double GetModuleSize(BinaryImage image, FinderTriple triple)
        {
            PointD topLeft = triple.TopLeft.Center;
            PointD topRight = triple.TopRight.Center;
            PointD bottomLeft = triple.BottomLeft.Center;

            double sum = 0;
            int count = 0;

            foreach (double size in new[]
            {
                MeasureModuleSize(image, topLeft, topRight),
                MeasureModuleSize(image, topRight, topLeft),
                MeasureModuleSize(image, topLeft, bottomLeft),
                MeasureModuleSize(image, bottomLeft, topLeft)
            })
            {
                if (size > 0)
                {
                    sum += size;
                    count++;
                }
            }

            return count > 0
                ? sum / count
                : (triple.TopLeft.ModuleSize + triple.TopRight.ModuleSize + triple.BottomLeft.ModuleSize) / 3;
        }

        // Measures the finder pattern at 'center' along the line to 'target'. Unlike a horizontal measurement this works for rotated codes.
        private static double MeasureModuleSize(BinaryImage image, PointD center, PointD target)
        {
            PointD direction = target - center;
            direction *= 1 / direction.Length;

            double forward = MeasureHalfPattern(image, center, direction);
            double backward = MeasureHalfPattern(image, center, direction * -1);
            return forward > 0 && backward > 0 ? (forward + backward) / FinderSize : 0;
        }

        // Returns the distance from the center to the outer edge of the pattern, where the color has changed three times.
        private static double MeasureHalfPattern(BinaryImage image, PointD center, PointD direction)
        {
            const double Step = 0.25;
            bool isBlack = true;
            int changes = 0;
            double maxDistance = image.Width + image.Height;

            for (double distance = 0; distance < maxDistance; distance += Step)
            {
                PointD point = center + (direction * distance);

                if (image.IsBlack(point) != isBlack)
                {
                    isBlack = !isBlack;
                    changes++;

                    if (changes == 3)
                    {
                        return distance;
                    }
                }

                if (point.X < 0 || point.Y < 0 || point.X > image.Width || point.Y > image.Height)
                {
                    break;
                }
            }

            return 0;
        }

        /// <summary>
        /// Looks for the small square near the bottom right corner, which reveals the perspective distortion.
        /// </summary>
        private static bool TryFindAlignmentPattern(
            BinaryImage image,
            PointD topLeft,
            PointD topRight,
            PointD bottomLeft,
            int size,
            out PointD result)
        {
            PointD right = (topRight - topLeft) * (1.0 / (size - FinderSize));
            PointD down = (bottomLeft - topLeft) * (1.0 / (size - FinderSize));
            PointD expected = topLeft + ((right + down) * (size - FinderSize - 3));
            double step = Math.Min(0.25, 1 / Math.Max(right.Length, 1));
            int steps = (int)(AlignmentSearchRadius / step);

            int fewestErrors = MaxAlignmentErrors + 1;
            double smallestDistance = double.MaxValue;
            PointD best = default(PointD);
            List<PointD> matches = new List<PointD>();

            for (int i = -steps; i <= steps; i++)
            {
                for (int j = -steps; j <= steps; j++)
                {
                    PointD candidate = expected + (right * (i * step)) + (down * (j * step));
                    int errors = CountAlignmentErrors(image, candidate, right, down, fewestErrors);

                    if (errors > fewestErrors || errors > MaxAlignmentErrors)
                    {
                        continue;
                    }

                    if (errors < fewestErrors)
                    {
                        fewestErrors = errors;
                        smallestDistance = double.MaxValue;
                        matches.Clear();
                    }

                    matches.Add(candidate);
                    double distance = (candidate - expected).Length;

                    if (distance < smallestDistance)
                    {
                        smallestDistance = distance;
                        best = candidate;
                    }
                }
            }

            if (matches.Count == 0)
            {
                result = default(PointD);
                return false;
            }

            // All positions inside the center module match equally well, so their average is the actual center.
            PointD sum = default(PointD);
            int count = 0;

            foreach (PointD match in matches)
            {
                if ((match - best).Length <= right.Length * 1.5)
                {
                    sum += match;
                    count++;
                }
            }

            result = sum * (1.0 / count);
            return true;
        }

        private static int CountAlignmentErrors(BinaryImage image, PointD center, PointD right, PointD down, int limit)
        {
            int errors = 0;

            for (int i = 0; i < AlignmentModuleCount && errors <= limit; i++)
            {
                int x = (i % 5) - 2;
                int y = (i / 5) - 2;
                bool expected = Math.Max(Math.Abs(x), Math.Abs(y)) != 1;

                if (image.IsBlack(center + (right * x) + (down * y)) != expected)
                {
                    errors++;
                }
            }

            return errors;
        }
    }
}
