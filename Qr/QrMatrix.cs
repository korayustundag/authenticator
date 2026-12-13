namespace Authenticator.Qr
{
    /// <summary>
    /// The square grid of modules of a QR code.
    /// </summary>
    internal sealed class QrMatrix
    {
        private readonly bool[] _modules;

        public QrMatrix(int size)
        {
            Size = size;
            _modules = new bool[size * size];
        }

        /// <summary>
        /// Gets the number of modules per side.
        /// </summary>
        public int Size { get; }

        /// <summary>
        /// Gets or sets a value indicating whether a module is dark.
        /// </summary>
        public bool this[int x, int y]
        {
            get => _modules[(y * Size) + x];
            set => _modules[(y * Size) + x] = value;
        }

        public void Fill(int left, int top, int width, int height)
        {
            for (int y = top; y < top + height; y++)
            {
                for (int x = left; x < left + width; x++)
                {
                    this[x, y] = true;
                }
            }
        }
    }
}
