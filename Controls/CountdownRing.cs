using System;
using System.Windows;
using System.Windows.Media;

namespace Authenticator.Controls
{
    /// <summary>
    /// A ring that shows the remaining part of a period.
    /// </summary>
    public sealed class CountdownRing : FrameworkElement
    {
        public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
            nameof(Value), typeof(double), typeof(CountdownRing), new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(
            nameof(Stroke), typeof(Brush), typeof(CountdownRing), new FrameworkPropertyMetadata(Brushes.Black, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty TrackProperty = DependencyProperty.Register(
            nameof(Track), typeof(Brush), typeof(CountdownRing), new FrameworkPropertyMetadata(Brushes.LightGray, FrameworkPropertyMetadataOptions.AffectsRender));

        private const double Thickness = 2.5;

        /// <summary>
        /// Gets or sets the remaining fraction, from 0 to 1.
        /// </summary>
        public double Value
        {
            get => (double)GetValue(ValueProperty);
            set => SetValue(ValueProperty, value);
        }

        public Brush Stroke
        {
            get => (Brush)GetValue(StrokeProperty);
            set => SetValue(StrokeProperty, value);
        }

        public Brush Track
        {
            get => (Brush)GetValue(TrackProperty);
            set => SetValue(TrackProperty, value);
        }

        protected override void OnRender(DrawingContext drawingContext)
        {
            double radius = (Math.Min(ActualWidth, ActualHeight) - Thickness) / 2;

            if (radius <= 0)
            {
                return;
            }

            Point center = new Point(ActualWidth / 2, ActualHeight / 2);
            drawingContext.DrawEllipse(null, CreatePen(Track), center, radius, radius);

            double value = Math.Min(Math.Max(Value, 0), 1);

            if (value >= 1)
            {
                drawingContext.DrawEllipse(null, CreatePen(Stroke), center, radius, radius);
                return;
            }

            if (value <= 0)
            {
                return;
            }

            // The arc ends at the top and shrinks clockwise.
            double angle = 2 * Math.PI * (1 - value);
            Point start = new Point(center.X + (radius * Math.Sin(angle)), center.Y - (radius * Math.Cos(angle)));
            Point end = new Point(center.X, center.Y - radius);
            StreamGeometry geometry = new StreamGeometry();

            using (StreamGeometryContext context = geometry.Open())
            {
                context.BeginFigure(start, isFilled: false, isClosed: false);
                context.ArcTo(end, new Size(radius, radius), 0, value > 0.5, SweepDirection.Clockwise, isStroked: true, isSmoothJoin: false);
            }

            geometry.Freeze();
            drawingContext.DrawGeometry(null, CreatePen(Stroke), geometry);
        }

        private static Pen CreatePen(Brush brush)
        {
            Pen pen = new Pen(brush, Thickness) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };

            if (pen.CanFreeze)
            {
                pen.Freeze();
            }

            return pen;
        }
    }
}
