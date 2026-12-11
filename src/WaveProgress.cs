using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace StillNotch
{
    internal sealed class WaveProgress : FrameworkElement
    {
        private static readonly Brush Dot = FrozenBrush(255, 227, 249, 233);
        private static readonly Pen Played = FrozenPen(FrozenBrush(255, 186, 231, 199));
        private static readonly Pen Remaining = FrozenPen(FrozenBrush(100, 255, 255, 255));
        private Geometry wave;
        private double waveWidth;
        private double waveHeight;
        private double runningRate;

        private static readonly DependencyProperty FractionProperty = DependencyProperty.Register(
            "Fraction", typeof(double), typeof(WaveProgress),
            new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

        internal void Synchronize(double fraction, double rate)
        {
            double displayed = (double)GetValue(FractionProperty);
            if (rate > 0 && rate == runningRate && Math.Abs(displayed - fraction) <= rate * 0.5)
                return;
            if (rate == 0 && runningRate == 0 && displayed == fraction)
                return;

            BeginAnimation(FractionProperty, null);
            SetValue(FractionProperty, fraction);
            runningRate = fraction < 1 ? rate : 0;
            if (runningRate > 0)
            {
                var animation = new DoubleAnimation(fraction, 1,
                    TimeSpan.FromSeconds(Math.Min(86400, (1 - fraction) / rate)));
                Timeline.SetDesiredFrameRate(animation, 30);
                BeginAnimation(FractionProperty, animation);
            }
        }

        protected override void OnRender(DrawingContext dc)
        {
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, ActualWidth, ActualHeight));
            const double padding = 5;
            double width = ActualWidth - 2 * padding;
            if (width <= 0)
                return;
            double y = ActualHeight / 2;
            if (wave == null || waveWidth != width || waveHeight != ActualHeight)
            {
                var geometry = new StreamGeometry();
                using (var shape = geometry.Open())
                {
                    shape.BeginFigure(new Point(padding, y), false, false);
                    const double halfWavelength = 7;
                    double x = 0;
                    while (x < width)
                    {
                        double length = Math.Min(halfWavelength, width - x);
                        double height = (((int)(x / halfWavelength) & 1) == 0 ? 4.8 : -4.8) *
                            (length / halfWavelength);
                        shape.QuadraticBezierTo(new Point(padding + x + length / 2, y + height),
                            new Point(padding + x + length, y), true, false);
                        x += length;
                    }
                }
                geometry.Freeze();
                wave = geometry;
                waveWidth = width;
                waveHeight = ActualHeight;
            }

            double position = padding + width * (double)GetValue(FractionProperty);
            dc.DrawLine(Remaining, new Point(position, y), new Point(padding + width, y));
            dc.PushClip(new RectangleGeometry(new Rect(0, 0, position, ActualHeight)));
            dc.DrawGeometry(null, Played, wave);
            dc.Pop();
            dc.DrawEllipse(Dot, null, new Point(position, y), 4.5, 4.5);
        }

        private static Brush FrozenBrush(byte a, byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
            brush.Freeze();
            return brush;
        }

        private static Pen FrozenPen(Brush brush)
        {
            var pen = new Pen(brush, 1.9)
            {
                StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round
            };
            pen.Freeze();
            return pen;
        }
    }
}

