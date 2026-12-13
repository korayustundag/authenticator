using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Authenticator.Helpers
{
    /// <summary>
    /// Keeps the content of a window out of screenshots and screen shares.
    /// </summary>
    internal static class ScreenCaptureProtection
    {
        private const uint WDA_MONITOR = 0x00000001;
        private const uint WDA_EXCLUDEFROMCAPTURE = 0x00000011;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint dwAffinity);

        public static void Apply(Window window)
        {
            IntPtr handle = new WindowInteropHelper(window).Handle;

            // Versions before Windows 10 2004 can only show a black area instead of hiding the window.
            if (handle != IntPtr.Zero && !SetWindowDisplayAffinity(handle, WDA_EXCLUDEFROMCAPTURE))
            {
                SetWindowDisplayAffinity(handle, WDA_MONITOR);
            }
        }
    }
}
