using System;
using System.Windows;
using System.Windows.Media;

namespace StillNotch
{
    internal sealed class WaveProgress : FrameworkElement
    {
        private static readonly Brush Dot = FrozenBrush(255, 227, 249, 233);
        private static readonly Pen Played = FrozenPen(FrozenBrush(255, 186, 231, 199));
        private static readonly Pen Remaining = FrozenPen(FrozenBrush(100, 255, 255, 255));
        private Geometry wave;
        private double waveWidth;
        private double fraction;

        internal double Fraction
        {
            set
            {
                if (value == fraction)
                    return;
                fraction = value;
                InvalidateVisual();
            }
        }

        protected override void OnRender(DrawingContext dc)
        {
            double width = ActualWidth - 8;
            if (width <= 0)
                return;
            double y = ActualHeight / 2;
            if (wave == null || waveWidth != width)
            {
                var geometry = new StreamGeometry();
                using (var shape = geometry.Open())
                {
                    shape.BeginFigure(new Point(4, y), false, false);
                    const double halfWavelength = 4;
                    double x = 0;
                    while (x < width)
                    {
                        double length = Math.Min(halfWavelength, width - x);
                        double height = (((int)(x / halfWavelength) & 1) == 0 ? 2.7 : -2.7) *
                            (length / halfWavelength);
                        shape.QuadraticBezierTo(new Point(4 + x + length / 2, y + height),
                            new Point(4 + x + length, y), true, false);
                        x += length;
                    }
                }
                geometry.Freeze();
                wave = geometry;
                waveWidth = width;
            }

            double position = 4 + width * fraction;
            dc.DrawLine(Remaining, new Point(position, y), new Point(4 + width, y));
            dc.PushClip(new RectangleGeometry(new Rect(0, 0, position, ActualHeight)));
            dc.DrawGeometry(null, Played, wave);
            dc.Pop();
            dc.DrawEllipse(Dot, null, new Point(position, y), 3.3, 3.3);
        }

        private static Brush FrozenBrush(byte a, byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
            brush.Freeze();
            return brush;
        }

        private static Pen FrozenPen(Brush brush)
        {
            var pen = new Pen(brush, 1.4)
            {
                StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round
            };
            pen.Freeze();
            return pen;
        }
    }
}

