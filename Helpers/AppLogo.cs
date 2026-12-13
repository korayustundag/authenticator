using System;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Authenticator.Helpers
{
    /// <summary>
    /// Provides the application icon in its highest resolution. An image element would use the smallest frame of the file.
    /// </summary>
    public static class AppLogo
    {
        public static ImageSource Large { get; } = BitmapDecoder
            .Create(new Uri("pack://application:,,,/logo1.ico"), BitmapCreateOptions.None, BitmapCacheOption.OnLoad)
            .Frames
            .OrderByDescending(frame => frame.PixelWidth)
            .First();
    }
}
