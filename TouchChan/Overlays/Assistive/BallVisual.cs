using System.Windows;
using System.Windows.Media;
using TouchChan.Models;

namespace TouchChan.Overlays;

internal sealed class BallVisual : ContainerVisual
{
    // One soft contact shadow, painted with the disc so drag only changes Offset.
    private static readonly Brush Shadow = Artwork.Freeze(new RadialGradientBrush
    {
        GradientStops =
        {
            new GradientStop(Color.FromArgb(42, 0, 0, 0), .68),
            new GradientStop(Color.FromArgb(20, 0, 0, 0), .84),
            new GradientStop(Color.FromArgb(0, 0, 0, 0), 1)
        }
    });
    private readonly DrawingVisual _body = new(), _center = new();
    private DotStyle? _drawnStyle;
    private double _diameter;

    public BallVisual()
    {
        Children.Add(_body);
        Children.Add(_center);
        RenderOptions.SetBitmapScalingMode(_center, BitmapScalingMode.HighQuality);
    }

    public void Update(Rect bounds, DotStyle style, double idle, double opacity = .4)
    {
        if (_drawnStyle != style || _diameter != bounds.Width)
        {
            _drawnStyle = style;
            _diameter = bounds.Width;
            double half = _diameter / 2;
            double scale = _diameter / AssistiveLayout.DotDiameter;
            using (var dc = _body.RenderOpen())
            {
                if (!style.Legacy)
                {
                    dc.DrawEllipse(Shadow, null, new Point(half, half + 2 * scale), half + 8 * scale, half + 8 * scale);
                    dc.DrawEllipse(Artwork.BallInk, null, new Point(half, half), half, half);
                }
                else dc.DrawRoundedRectangle(Artwork.BallInk, null, new Rect(0, 0, _diameter, _diameter),
                    style.CornerRadius * scale, style.CornerRadius * scale);
            }
            double side = style.CenterDiameter * scale, inset = half - side / 2;
            using (var dc = _center.RenderOpen())
                dc.DrawImage(Artwork.CenterImage(style), new Rect(inset, inset, side, side));
        }
        Offset = (Vector)bounds.Location;
        _body.Opacity = 1 - idle * (1.1 - opacity);
        _center.Opacity = 1 - idle * (1 - opacity);
    }
}
