using System;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Authenticator.Qr
{
    /// <summary>
    /// Converts image files and clipboard images for <see cref="QrCodeReader"/>.
    /// </summary>
    internal static class ImageLoader
    {
        private const int BytesPerPixel = 4;
        private const long MaxPixelCount = 100_000_000;

        /// <summary>
        /// Decodes an image file. Returns <see langword="null"/> if the data is not a supported image.
        /// </summary>
        public static LuminanceImage TryLoad(byte[] data)
        {
            try
            {
                using (MemoryStream stream = new MemoryStream(data, writable: false))
                {
                    BitmapDecoder decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad);
                    return FromBitmap(decoder.Frames[0]);
                }
            }
            catch (Exception exception) when (exception is NotSupportedException
                || exception is FileFormatException
                || exception is IOException
                || exception is ArgumentException
                || exception is OverflowException)
            {
                return null;
            }
        }

        public static unsafe LuminanceImage FromBitmap(BitmapSource bitmap)
        {
            int width = bitmap.PixelWidth;
            int height = bitmap.PixelHeight;

            if ((long)width * height > MaxPixelCount)
            {
                throw new NotSupportedException("The image is too large.");
            }

            byte[] pixels = new byte[width * height * BytesPerPixel];
            new FormatConvertedBitmap(bitmap, PixelFormats.Bgra32, null, 0).CopyPixels(pixels, width * BytesPerPixel, 0);

            // Some applications put images on the clipboard whose alpha channel is zero although they are opaque.
            bool hasAlpha = false;

            for (int i = BytesPerPixel - 1; i < pixels.Length && !hasAlpha; i += BytesPerPixel)
            {
                hasAlpha = pixels[i] != 0;
            }

            fixed (byte* source = pixels)
            {
                return LuminanceImage.FromBgra(source, width, height, hasAlpha);
            }
        }
    }
}
