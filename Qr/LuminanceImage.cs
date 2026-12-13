namespace Authenticator.Qr
{
    /// <summary>
    /// An 8-bit grayscale image.
    /// </summary>
    internal sealed class LuminanceImage
    {
        private const int BytesPerPixel = 4;

        public LuminanceImage(int width, int height, byte[] pixels)
        {
            Width = width;
            Height = height;
            Pixels = pixels;
        }

        public int Width { get; }

        public int Height { get; }

        public byte[] Pixels { get; }

        /// <summary>
        /// Converts a 32-bit BGRA image without padding between the rows.
        /// </summary>
        /// <param name="source">The first pixel.</param>
        /// <param name="width">The width in pixels.</param>
        /// <param name="height">The height in pixels.</param>
        /// <param name="hasAlpha">Whether the image is blended with a white background using its alpha channel.</param>
        public static unsafe LuminanceImage FromBgra(byte* source, int width, int height, bool hasAlpha)
        {
            byte[] pixels = new byte[width * height];

            fixed (byte* destination = pixels)
            {
                byte* end = destination + pixels.Length;

                for (byte* p = destination; p < end; p++)
                {
                    int luminance = ((source[0] * 29) + (source[1] * 150) + (source[2] * 77)) >> 8;

                    if (hasAlpha)
                    {
                        int alpha = source[3];
                        luminance = ((luminance * alpha) + (255 * (255 - alpha))) / 255;
                    }

                    *p = (byte)luminance;
                    source += BytesPerPixel;
                }
            }

            return new LuminanceImage(width, height, pixels);
        }

        /// <summary>
        /// Returns the image at half its size. This suppresses noise in large photos.
        /// </summary>
        public LuminanceImage Halve()
        {
            int width = Width / 2;
            int height = Height / 2;
            byte[] pixels = new byte[width * height];
            int index = 0;

            for (int y = 0; y < height; y++)
            {
                int row = y * 2 * Width;

                for (int x = 0; x < width; x++)
                {
                    int i = row + (x * 2);
                    pixels[index++] = (byte)((Pixels[i] + Pixels[i + 1] + Pixels[i + Width] + Pixels[i + Width + 1] + 2) >> 2);
                }
            }

            return new LuminanceImage(width, height, pixels);
        }
    }
}
