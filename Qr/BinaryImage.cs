using System;

namespace Authenticator.Qr
{
    /// <summary>
    /// A black-and-white image.
    /// </summary>
    internal sealed class BinaryImage
    {
        private const int BlockSize = 8;
        private const int BlockPixelCount = BlockSize * BlockSize;
        private const int MinContrast = 24;
        private const int NeighborhoodRadius = 2;
        private const byte MiddleGray = 128;

        private readonly bool[] _isBlack;

        private BinaryImage(int width, int height, bool[] isBlack)
        {
            Width = width;
            Height = height;
            _isBlack = isBlack;
        }

        public int Width { get; }

        public int Height { get; }

        /// <summary>
        /// Uses one threshold for all pixels. This is ideal for screenshots, where a code is black on white.
        /// </summary>
        public static BinaryImage FromGlobalThreshold(LuminanceImage image)
        {
            byte[] pixels = image.Pixels;
            bool[] isBlack = new bool[pixels.Length];

            for (int i = 0; i < pixels.Length; i++)
            {
                isBlack[i] = pixels[i] < MiddleGray;
            }

            return new BinaryImage(image.Width, image.Height, isBlack);
        }

        /// <summary>
        /// Compares every pixel with the average of its surroundings. This handles colored codes and uneven lighting.
        /// Returns <see langword="null"/> if the image is too small.
        /// </summary>
        public static BinaryImage FromLocalThreshold(LuminanceImage image)
        {
            int width = image.Width;
            int height = image.Height;
            int columns = (width + BlockSize - 1) / BlockSize;
            int rows = (height + BlockSize - 1) / BlockSize;
            const int MinBlocks = (2 * NeighborhoodRadius) + 1;

            if (columns <= MinBlocks || rows <= MinBlocks)
            {
                return null;
            }

            int[] averages = GetBlockAverages(image, columns, rows);
            byte[] pixels = image.Pixels;
            bool[] isBlack = new bool[pixels.Length];

            for (int row = 0; row < rows; row++)
            {
                int centerRow = Math.Min(Math.Max(row, NeighborhoodRadius), rows - NeighborhoodRadius - 1);
                int endY = Math.Min((row + 1) * BlockSize, height);

                for (int column = 0; column < columns; column++)
                {
                    int centerColumn = Math.Min(Math.Max(column, NeighborhoodRadius), columns - NeighborhoodRadius - 1);
                    int sum = 0;

                    for (int r = centerRow - NeighborhoodRadius; r <= centerRow + NeighborhoodRadius; r++)
                    {
                        for (int c = centerColumn - NeighborhoodRadius; c <= centerColumn + NeighborhoodRadius; c++)
                        {
                            sum += averages[(r * columns) + c];
                        }
                    }

                    int threshold = sum / (MinBlocks * MinBlocks);
                    int endX = Math.Min((column + 1) * BlockSize, width);

                    for (int y = row * BlockSize; y < endY; y++)
                    {
                        for (int x = column * BlockSize; x < endX; x++)
                        {
                            int i = (y * width) + x;
                            isBlack[i] = pixels[i] <= threshold;
                        }
                    }
                }
            }

            return new BinaryImage(width, height, isBlack);
        }

        /// <summary>
        /// Swaps black and white in place, for light codes on a dark background.
        /// </summary>
        public void Invert()
        {
            for (int i = 0; i < _isBlack.Length; i++)
            {
                _isBlack[i] = !_isBlack[i];
            }
        }

        /// <summary>
        /// Returns the color of a pixel. Pixels outside of the image are white.
        /// </summary>
        public bool IsBlack(int x, int y)
        {
            return (uint)x < (uint)Width && (uint)y < (uint)Height && _isBlack[(y * Width) + x];
        }

        public bool IsBlack(PointD point) => IsBlack((int)Math.Floor(point.X), (int)Math.Floor(point.Y));

        private static int[] GetBlockAverages(LuminanceImage image, int columns, int rows)
        {
            byte[] pixels = image.Pixels;
            int[] averages = new int[columns * rows];

            for (int row = 0; row < rows; row++)
            {
                int top = Math.Min(row * BlockSize, image.Height - BlockSize);

                for (int column = 0; column < columns; column++)
                {
                    int left = Math.Min(column * BlockSize, image.Width - BlockSize);
                    int sum = 0;
                    int minimum = 255;
                    int maximum = 0;

                    for (int y = top; y < top + BlockSize; y++)
                    {
                        int offset = (y * image.Width) + left;

                        for (int i = offset; i < offset + BlockSize; i++)
                        {
                            int value = pixels[i];
                            sum += value;
                            minimum = Math.Min(minimum, value);
                            maximum = Math.Max(maximum, value);
                        }
                    }

                    int average = sum / BlockPixelCount;
                    int index = (row * columns) + column;

                    if (maximum - minimum <= MinContrast)
                    {
                        // A uniform block is assumed to be background unless the blocks before it suggest that it is the inside of a dark area.
                        average = minimum / 2;

                        if (row > 0 && column > 0)
                        {
                            int neighbors = (averages[index - columns] + (2 * averages[index - 1]) + averages[index - columns - 1]) / 4;

                            if (minimum < neighbors)
                            {
                                average = neighbors;
                            }
                        }
                    }

                    averages[index] = average;
                }
            }

            return averages;
        }
    }
}
