using System;

namespace Authenticator.Qr
{
    /// <summary>
    /// A point or vector with floating-point coordinates. The pixel (0, 0) covers the area from (0, 0) to (1, 1).
    /// </summary>
    internal struct PointD
    {
        public PointD(double x, double y)
        {
            X = x;
            Y = y;
        }

        public double X { get; }

        public double Y { get; }

        public double Length => Math.Sqrt((X * X) + (Y * Y));

        public static PointD operator +(PointD left, PointD right) => new PointD(left.X + right.X, left.Y + right.Y);

        public static PointD operator -(PointD left, PointD right) => new PointD(left.X - right.X, left.Y - right.Y);

        public static PointD operator *(PointD vector, double factor) => new PointD(vector.X * factor, vector.Y * factor);

        /// <summary>
        /// Returns a positive value if the shortest turn from the left to the right vector is clockwise on the screen.
        /// </summary>
        public static double Cross(PointD left, PointD right) => (left.X * right.Y) - (left.Y * right.X);
    }
}
