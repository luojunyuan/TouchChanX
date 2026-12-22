using System.Windows;

namespace TouchChan.Models;

/// <summary>All geometry is in client DIPs. Only the native region needs physical pixels.</summary>
internal readonly record struct AssistiveLayout(double Width, double Height)
{
    public const double DotDiameter = 64;
    public const double MenuSize = 320;
    public double Dot => Math.Min(DotDiameter, Math.Min(Width, Height));
    public double Menu => Math.Min(MenuSize, Math.Min(Width, Height));
    public Point Center => new((Width - Menu) / 2, (Height - Menu) / 2);
    private double Right => Width - Dot;
    private double Bottom => Height - Dot;

    public Point Clamp(Point p) => new(Math.Clamp(p.X, 0, Right), Math.Clamp(p.Y, 0, Bottom));

    public Point Anchor(DockPosition dock)
    {
        var fraction = Math.Clamp(dock.Fraction, 0, 1);
        return dock.Side switch
        {
            DockEdge.Left => new(0, Bottom * fraction),
            DockEdge.Top => new(Right * fraction, 0),
            DockEdge.Bottom => new(Right * fraction, Bottom),
            _ => new(Right, Bottom * fraction)
        };
    }

    public DockPosition NearestEdge(Point position)
    {
        var p = Clamp(position);
        var horizontal = Math.Min(p.X, Right - p.X);
        var vertical = Math.Min(p.Y, Bottom - p.Y);
        return horizontal <= vertical
            ? new(p.X <= Right / 2 ? DockEdge.Left : DockEdge.Right, Bottom > 0 ? p.Y / Bottom : 0)
            : new(p.Y <= Bottom / 2 ? DockEdge.Top : DockEdge.Bottom, Right > 0 ? p.X / Right : 0);
    }

    public static double CornerRatio(bool legacy) => legacy ? .23 : .5;
}
