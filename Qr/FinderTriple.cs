using System;

namespace Authenticator.Qr
{
    /// <summary>
    /// Three finder patterns that could belong to the same QR code.
    /// </summary>
    internal sealed class FinderTriple
    {
        private const double MaxModuleSizeRatio = 1.6;
        private const double MaxDeviation = 0.6;
        private const double MinSideInModules = 10;
        private const double MaxSideInModules = 200;

        private FinderTriple(FinderPattern topLeft, FinderPattern topRight, FinderPattern bottomLeft, double deviation)
        {
            TopLeft = topLeft;
            TopRight = topRight;
            BottomLeft = bottomLeft;
            Deviation = deviation;
        }

        public FinderPattern TopLeft { get; }

        public FinderPattern TopRight { get; }

        public FinderPattern BottomLeft { get; }

        /// <summary>
        /// Gets a measure of how much the patterns differ from the corners of a perfect square.
        /// </summary>
        public double Deviation { get; }

        /// <summary>
        /// Arranges three patterns. Returns <see langword="null"/> if they cannot belong to the same code.
        /// </summary>
        public static FinderTriple TryCreate(FinderPattern a, FinderPattern b, FinderPattern c)
        {
            double smallest = Math.Min(a.ModuleSize, Math.Min(b.ModuleSize, c.ModuleSize));
            double largest = Math.Max(a.ModuleSize, Math.Max(b.ModuleSize, c.ModuleSize));

            if (largest > smallest * MaxModuleSizeRatio)
            {
                return null;
            }

            double ab = (b.Center - a.Center).Length;
            double ac = (c.Center - a.Center).Length;
            double bc = (c.Center - b.Center).Length;

            // The corner is opposite the longest side.
            if (ab >= ac && ab >= bc)
            {
                return TryCreate(c, a, b, ac, bc, ab, largest / smallest);
            }

            return ac >= bc
                ? TryCreate(b, a, c, ab, bc, ac, largest / smallest)
                : TryCreate(a, b, c, ab, ac, bc, largest / smallest);
        }

        private static FinderTriple TryCreate(
            FinderPattern corner,
            FinderPattern first,
            FinderPattern second,
            double firstSide,
            double secondSide,
            double diagonal,
            double moduleSizeRatio)
        {
            double side = (firstSide + secondSide) / 2;
            double sideInModules = side * 3 / (corner.ModuleSize + first.ModuleSize + second.ModuleSize);

            if (sideInModules < MinSideInModules || sideInModules > MaxSideInModules)
            {
                return null;
            }

            double deviation = (Math.Abs(firstSide - secondSide) / side)
                + Math.Abs((diagonal / (side * Math.Sqrt(2))) - 1)
                + ((moduleSizeRatio - 1) / 2);

            if (deviation > MaxDeviation)
            {
                return null;
            }

            return PointD.Cross(first.Center - corner.Center, second.Center - corner.Center) > 0
                ? new FinderTriple(corner, first, second, deviation)
                : new FinderTriple(corner, second, first, deviation);
        }
    }
}
