using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using Authenticator.Qr;

namespace Authenticator.Views
{
    /// <summary>
    /// Covers a monitor with its picture and lets the user draw a rectangle.
    /// </summary>
    internal partial class RegionWindow : Window
    {
        // Anything smaller is a click rather than a rectangle.
        private const double MinSelectionSize = 12;
        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_NOACTIVATE = 0x0010;

        private readonly MonitorImage _monitor;
        private Point _start;
        private bool _isSelecting;

        public RegionWindow(MonitorImage monitor)
        {
            _monitor = monitor;
            InitializeComponent();
            ScreenImage.Source = monitor.Image;
        }

        /// <summary>
        /// Occurs when the user has drawn a rectangle. The argument is this part of the picture.
        /// </summary>
        public event Action<BitmapSource> RegionSelected;

        public event Action WholeScreenRequested;

        public event Action Canceled;

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);

            if (CaptureMouse())
            {
                BeginSelection(e.GetPosition(this));
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            UpdateSelection(e.GetPosition(this));
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonUp(e);
            UpdateSelection(e.GetPosition(this));
            EndSelection();
            ReleaseMouseCapture();
        }

        // Another application can take the mouse away while the button is still pressed.
        protected override void OnLostMouseCapture(MouseEventArgs e)
        {
            base.OnLostMouseCapture(e);
            ResetSelection();
        }

        protected override void OnMouseRightButtonUp(MouseButtonEventArgs e)
        {
            base.OnMouseRightButtonUp(e);
            Canceled?.Invoke();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);

            if (e.Key == Key.Escape)
            {
                Canceled?.Invoke();
            }
            else if (e.Key == Key.Enter)
            {
                WholeScreenRequested?.Invoke();
            }
        }

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

        private void BeginSelection(Point position)
        {
            _start = position;
            _isSelecting = true;
            Hint.Visibility = Visibility.Collapsed;
            SelectionFrame.Visibility = Visibility.Visible;
            UpdateSelection(position);
        }

        private void UpdateSelection(Point position)
        {
            if (!_isSelecting)
            {
                return;
            }

            // The mouse can leave the window while the button is pressed.
            Rect selection = Rect.Intersect(new Rect(_start, position), ScreenGeometry.Rect);
            SelectionGeometry.Rect = selection;
            SelectionFrame.Width = selection.Width;
            SelectionFrame.Height = selection.Height;
            Canvas.SetLeft(SelectionFrame, selection.X);
            Canvas.SetTop(SelectionFrame, selection.Y);
        }

        private void EndSelection()
        {
            if (!_isSelecting)
            {
                return;
            }

            Rect selection = SelectionGeometry.Rect;
            ResetSelection();

            if (selection.Width >= MinSelectionSize && selection.Height >= MinSelectionSize)
            {
                RegionSelected?.Invoke(Crop(selection));
            }
        }

        private void ResetSelection()
        {
            _isSelecting = false;
            SelectionGeometry.Rect = Rect.Empty;
            SelectionFrame.Visibility = Visibility.Collapsed;
            Hint.Visibility = Visibility.Visible;
        }

        private BitmapSource Crop(Rect selection)
        {
            BitmapSource image = _monitor.Image;
            double scaleX = image.PixelWidth / ActualWidth;
            double scaleY = image.PixelHeight / ActualHeight;
            int left = (int)Math.Floor(selection.Left * scaleX);
            int top = (int)Math.Floor(selection.Top * scaleY);
            int right = Math.Min((int)Math.Ceiling(selection.Right * scaleX), image.PixelWidth);
            int bottom = Math.Min((int)Math.Ceiling(selection.Bottom * scaleY), image.PixelHeight);

            CroppedBitmap region = new CroppedBitmap(image, new Int32Rect(left, top, right - left, bottom - top));
            region.Freeze();
            return region;
        }

        private void Window_SourceInitialized(object sender, EventArgs e)
        {
            Int32Rect bounds = _monitor.Bounds;
            SetWindowPos(
                new WindowInteropHelper(this).Handle, IntPtr.Zero, bounds.X, bounds.Y, bounds.Width, bounds.Height, SWP_NOZORDER | SWP_NOACTIVATE);
        }

        private void Window_SizeChanged(object sender, SizeChangedEventArgs e) => ScreenGeometry.Rect = new Rect(e.NewSize);
    }
}
