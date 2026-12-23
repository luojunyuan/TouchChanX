using System.Windows;

namespace TouchChan.Models;

/// <summary>WpfTouch docking in game client DIPs. Only the HWND region uses physical pixels.</summary>
internal readonly record struct AssistiveLayout(double Width, double Height, double Diameter = AssistiveLayout.DotDiameter)
{
    public const double DotDiameter = 76;
    public const int MenuSide = 390;
    private const double PadX = 9, PadY = 10;
    public double Dot => Math.Min(Diameter, Math.Min(Width, Height));
    public double Right => Math.Max(0, Width - Dot);
    public double Bottom => Math.Max(0, Height - Dot);
    public Vector Radius => new(Dot / 2, Dot / 2);
    public Point Validate(Point p) => new(Constrain(p.X, Right, PadX), Constrain(p.Y, Bottom, PadY));
    private static double Constrain(double v, double hi, double gap) => hi < 2 * gap ? hi / 2 : Math.Clamp(v, gap, hi - gap);

    // WpfTouch checks the corners first and uses asymmetric horizontal cutoffs.
    public Point Closest(Point p, bool offsetByMidpoint)
    {
        var (x, y) = (p.X, p.Y);
        var half = Dot / 2;
        bool top = y - half < 30, bottom = y + half > Height - 30;
        bool left = x - half < 30, right = x + half > Width - 30;
        if ((top || bottom) && (left || right)) p = new(left ? 0 : Width, top ? 0 : Height);
        else if (x > 50 && x < Width - Dot && (y < 80 || y > Height - 80))
            p = new(x, y < 80 ? 0 : Height);
        else p = new(x < Width * .5 ? 0 : Width, y);
        if (offsetByMidpoint) p -= Radius;
        // Match WpfTouch truncation for negative values at the top and left edges.
        return new((int)(p.X + .5), (int)(p.Y + .5));
    }

    // The fraction measures the raw top-left along the full edge before applying insets.
    public DockPosition Remember(Point raw)
    {
        if (raw.X <= PadX) return new(DockEdge.Left, Unit(raw.Y / Height));
        if (raw.X >= Right - PadX) return new(DockEdge.Right, Unit(raw.Y / Height));
        return new(raw.Y <= PadY ? DockEdge.Top : DockEdge.Bottom, Unit(raw.X / Width));
    }

    private static double Unit(double x) => double.IsFinite(x) ? Math.Clamp(x, 0, 1) : 0;

    private Point SavedOrigin(DockPosition d) => d.Side switch
    {
        DockEdge.Top => new(Width * d.Fraction, 0),
        DockEdge.Bottom => new(Width * d.Fraction, Bottom),
        DockEdge.Left => new(0, Height * d.Fraction),
        _ => new(Right, Height * d.Fraction)
    };

    public Point RestoreRaw(DockPosition d) => Closest(SavedOrigin(d), false);

    public Point Anchor(DockPosition d)
    {
        // On very narrow clients the two edge zones overlap. Respect the saved side.
        return Validate(Width < 2 * Dot || Height < 2 * Dot ? SavedOrigin(d) : RestoreRaw(d));
    }

    // A fling starts from the last saved edge and moves by a third of the client height.
    public Point Flick(DockPosition previous, Direction dir)
    {
        var p = RestoreRaw(previous);
        var (x, y) = (p.X, p.Y);
        var third = Height / 3;
        var shifted = dir switch
        {
            Direction.Up when y > 0 => new(x, y - third),
            Direction.Down when y < Bottom => new(x, y + third),
            Direction.Left when x > 0 => new(0, y),
            Direction.Right when x < Right => new(Right, y),
            Direction.UpRight when x < Right && y > 0 => new(Right, y - third),
            Direction.UpLeft when x > 0 && y > 0 => new(0, y - third),
            Direction.DownLeft when x > 0 && y < Bottom => new(0, y + third),
            Direction.DownRight when x < Right && y < Bottom => new(Right, y + third),
            _ => p
        };
        return Closest(shifted, false);
    }

    // Permit a third of the dot to hang past an edge while the pointer is still inside.
    public Point LimitDrag(Point origin)
    {
        double extra = Dot / 3;
        return new(Math.Clamp(origin.X, -extra, Right + extra),
                   Math.Clamp(origin.Y, -extra, Bottom + extra));
    }

    public bool Contains(Point p) =>
        p.X >= 0 && p.X < Width && p.Y >= 0 && p.Y < Height;

    // A captured move can jump from inside to far beyond a corner. Intersect
    // the segment with the first side it crosses, ignoring motion outside.
    public Point ExitPoint(Point last, Point outside)
    {
        Vector d = outside - last;
        double t = 1;
        if (outside.X < 0) t = -last.X / d.X;
        else if (outside.X >= Width) t = (Width - last.X) / d.X;
        if (outside.Y < 0) t = Math.Min(t, -last.Y / d.Y);
        else if (outside.Y >= Height) t = Math.Min(t, (Height - last.Y) / d.Y);
        return last + d * t;
    }

    public Rect MenuFrame(Point anchor)
    {
        double margin = Math.Min(10, Math.Min(Width, Height) / 10);
        double side = Math.Min(MenuSide, Math.Min(Width, Height) - 2 * margin);
        double top = anchor.Y + (Dot - side) * .5;
        if (top + side + Dot > Height) top = Height - margin - side - Dot;
        else if (top < Dot) top = margin + Dot;
        double x = Math.Round((Width - side) / 2, MidpointRounding.AwayFromZero);
        double y = Math.Round(top, MidpointRounding.AwayFromZero);
        return new(Math.Clamp(x, 0, Width - side), Math.Clamp(y, margin, Math.Max(margin, Height - side - margin)), side, side);
    }
}
