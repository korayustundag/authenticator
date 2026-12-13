namespace Authenticator.Qr
{
    /// <summary>
    /// One of the three large squares in the corners of a QR code.
    /// </summary>
    internal sealed class FinderPattern
    {
        public FinderPattern(PointD center, double moduleSize, int count)
        {
            Center = center;
            ModuleSize = moduleSize;
            Count = count;
        }

        public PointD Center { get; }

        /// <summary>
        /// Gets the estimated width of a module in pixels.
        /// </summary>
        public double ModuleSize { get; }

        /// <summary>
        /// Gets the number of rows in which the pattern was found.
        /// </summary>
        public int Count { get; }
    }
}
