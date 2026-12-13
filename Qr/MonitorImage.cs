using System.Windows;
using System.Windows.Media.Imaging;

namespace Authenticator.Qr
{
    /// <summary>
    /// A picture of one monitor.
    /// </summary>
    internal sealed class MonitorImage
    {
        public MonitorImage(BitmapSource image, Int32Rect bounds)
        {
            Image = image;
            Bounds = bounds;
        }

        /// <summary>
        /// Gets the picture with the native resolution of the monitor. It can be used on any thread.
        /// </summary>
        public BitmapSource Image { get; }

        /// <summary>
        /// Gets the position of the monitor in the coordinates that windows of this application use. If the monitors have
        /// different DPI settings, the size differs from the size of the picture.
        /// </summary>
        public Int32Rect Bounds { get; }
    }
}
