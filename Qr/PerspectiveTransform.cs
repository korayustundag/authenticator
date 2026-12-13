using System;

namespace Authenticator.Qr
{
    /// <summary>
    /// Maps module coordinates of a QR code to pixel coordinates.
    /// </summary>
    internal sealed class PerspectiveTransform
    {
        private const int UnknownCount = 8;

        private readonly double[] _coefficients;

        private PerspectiveTransform(double[] coefficients)
        {
            _coefficients = coefficients;
        }

        /// <summary>
        /// Creates the transform that maps four source points to four destination points.
        /// Returns <see langword="null"/> if three of the points are on a line.
        /// </summary>
        public static PerspectiveTransform TryCreate(PointD[] source, PointD[] destination)
        {
            // Each point contributes two linear equations: x' = (ax + by + c) / (gx + hy + 1) and y' = (dx + ey + f) / (gx + hy + 1).
            double[,] m = new double[UnknownCount, UnknownCount + 1];

            for (int i = 0; i < source.Length; i++)
            {
                int row = 2 * i;
                PointD s = source[i];
                PointD d = destination[i];

                m[row, 0] = s.X;
                m[row, 1] = s.Y;
                m[row, 2] = 1;
                m[row, 6] = -s.X * d.X;
                m[row, 7] = -s.Y * d.X;
                m[row, 8] = d.X;

                m[row + 1, 3] = s.X;
                m[row + 1, 4] = s.Y;
                m[row + 1, 5] = 1;
                m[row + 1, 6] = -s.X * d.Y;
                m[row + 1, 7] = -s.Y * d.Y;
                m[row + 1, 8] = d.Y;
            }

            double[] coefficients = Solve(m);
            return coefficients == null ? null : new PerspectiveTransform(coefficients);
        }

        public PointD Map(double x, double y)
        {
            double[] c = _coefficients;
            double denominator = (c[6] * x) + (c[7] * y) + 1;

            return new PointD(
                ((c[0] * x) + (c[1] * y) + c[2]) / denominator,
                ((c[3] * x) + (c[4] * y) + c[5]) / denominator);
        }

        // Gauss-Jordan elimination with partial pivoting. The last column of the matrix holds the right-hand side.
        private static double[] Solve(double[,] m)
        {
            for (int column = 0; column < UnknownCount; column++)
            {
                int pivot = column;

                for (int row = column + 1; row < UnknownCount; row++)
                {
                    if (Math.Abs(m[row, column]) > Math.Abs(m[pivot, column]))
                    {
                        pivot = row;
                    }
                }

                if (Math.Abs(m[pivot, column]) < 1e-9)
                {
                    return null;
                }

                for (int i = column; i <= UnknownCount; i++)
                {
                    double value = m[pivot, i];
                    m[pivot, i] = m[column, i];
                    m[column, i] = value;
                }

                for (int row = 0; row < UnknownCount; row++)
                {
                    if (row == column)
                    {
                        continue;
                    }

                    double factor = m[row, column] / m[column, column];

                    for (int i = column; i <= UnknownCount; i++)
                    {
                        m[row, i] -= factor * m[column, i];
                    }
                }
            }

            double[] result = new double[UnknownCount];

            for (int i = 0; i < UnknownCount; i++)
            {
                result[i] = m[i, UnknownCount] / m[i, i];
            }

            return result;
        }
    }
}
