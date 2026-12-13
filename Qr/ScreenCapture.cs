using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Authenticator.Qr
{
    /// <summary>
    /// Takes a picture of every monitor.
    /// </summary>
    internal static class ScreenCapture
    {
        private const double DefaultDpi = 96;
        private const int BytesPerPixel = 4;
        private const uint SRCCOPY = 0x00CC0020;
        private const uint CAPTUREBLT = 0x40000000;
        private const uint DIB_RGB_COLORS = 0;

        private static readonly IntPtr DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE = new IntPtr(-3);

        private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdc, IntPtr lprcMonitor, IntPtr dwData);

        public static IReadOnlyList<MonitorImage> Capture()
        {
            List<IntPtr> monitors = new List<IntPtr>();

            bool AddMonitor(IntPtr monitor, IntPtr hdc, IntPtr rectangle, IntPtr data)
            {
                monitors.Add(monitor);
                return true;
            }

            if (!EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, AddMonitor, IntPtr.Zero) || monitors.Count == 0)
            {
                throw new Win32Exception("No monitor was found.");
            }

            MonitorImage[] images = new MonitorImage[monitors.Count];

            for (int i = 0; i < images.Length; i++)
            {
                images[i] = new MonitorImage(Capture(monitors[i]), GetBounds(monitors[i]));
            }

            return images;
        }

        private static BitmapSource Capture(IntPtr monitor)
        {
            IntPtr previousContext = SetDpiAwareness(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE);
            IntPtr screen = IntPtr.Zero;
            IntPtr memory = IntPtr.Zero;
            IntPtr bitmap = IntPtr.Zero;

            try
            {
                Int32Rect bounds = GetBounds(monitor);
                int width = bounds.Width;
                int height = bounds.Height;

                // A negative height stores the rows from top to bottom.
                BITMAPINFOHEADER header = new BITMAPINFOHEADER
                {
                    biSize = (uint)Marshal.SizeOf(typeof(BITMAPINFOHEADER)),
                    biWidth = width,
                    biHeight = -height,
                    biPlanes = 1,
                    biBitCount = 32
                };

                screen = GetDC(IntPtr.Zero);
                memory = CreateCompatibleDC(screen);
                bitmap = CreateDIBSection(memory, ref header, DIB_RGB_COLORS, out IntPtr bits, IntPtr.Zero, 0);

                if (bitmap == IntPtr.Zero)
                {
                    throw new Win32Exception();
                }

                IntPtr previousObject = SelectObject(memory, bitmap);
                bool succeeded = BitBlt(memory, 0, 0, width, height, screen, bounds.X, bounds.Y, SRCCOPY | CAPTUREBLT);
                int error = Marshal.GetLastWin32Error();
                GdiFlush();
                SelectObject(memory, previousObject);

                if (!succeeded)
                {
                    throw new Win32Exception(error);
                }

                int stride = width * BytesPerPixel;
                BitmapSource image = BitmapSource.Create(width, height, DefaultDpi, DefaultDpi, PixelFormats.Bgr32, null, bits, stride * height, stride);
                image.Freeze();
                return image;
            }
            finally
            {
                if (bitmap != IntPtr.Zero)
                {
                    DeleteObject(bitmap);
                }

                if (memory != IntPtr.Zero)
                {
                    DeleteDC(memory);
                }

                if (screen != IntPtr.Zero)
                {
                    ReleaseDC(IntPtr.Zero, screen);
                }

                if (previousContext != IntPtr.Zero)
                {
                    SetDpiAwareness(previousContext);
                }
            }
        }

        // The result depends on the DPI awareness of the current thread.
        private static Int32Rect GetBounds(IntPtr monitor)
        {
            MONITORINFO info = new MONITORINFO { cbSize = (uint)Marshal.SizeOf(typeof(MONITORINFO)) };

            if (!GetMonitorInfo(monitor, ref info))
            {
                throw new Win32Exception("The monitor is no longer available.");
            }

            RECT bounds = info.rcMonitor;
            return new Int32Rect(bounds.left, bounds.top, bounds.right - bounds.left, bounds.bottom - bounds.top);
        }

        // Without this, Windows reports scaled coordinates for monitors whose DPI differs from that of the primary monitor.
        private static IntPtr SetDpiAwareness(IntPtr context)
        {
            try
            {
                return SetThreadDpiAwarenessContext(context);
            }
            catch (EntryPointNotFoundException)
            {
                // Windows versions before 10.0.14393.
                return IntPtr.Zero;
            }
        }

        [DllImport("user32.dll")]
        private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr dpiContext);

        [DllImport("user32.dll")]
        private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr lprcClip, MonitorEnumProc lpfnEnum, IntPtr dwData);

        [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
        private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

        [DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateCompatibleDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteDC(IntPtr hdc);

        [DllImport("gdi32.dll", SetLastError = true)]
        private static extern IntPtr CreateDIBSection(
            IntPtr hdc, ref BITMAPINFOHEADER pbmi, uint usage, out IntPtr ppvBits, IntPtr hSection, uint offset);

        [DllImport("gdi32.dll")]
        private static extern IntPtr SelectObject(IntPtr hdc, IntPtr h);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr ho);

        [DllImport("gdi32.dll")]
        private static extern bool GdiFlush();

        [DllImport("gdi32.dll", SetLastError = true)]
        private static extern bool BitBlt(
            IntPtr hdc, int x, int y, int cx, int cy, IntPtr hdcSrc, int x1, int y1, uint rop);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int left;
            public int top;
            public int right;
            public int bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MONITORINFO
        {
            public uint cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAPINFOHEADER
        {
            public uint biSize;
            public int biWidth;
            public int biHeight;
            public ushort biPlanes;
            public ushort biBitCount;
            public uint biCompression;
            public uint biSizeImage;
            public int biXPelsPerMeter;
            public int biYPelsPerMeter;
            public uint biClrUsed;
            public uint biClrImportant;
        }
    }
}
