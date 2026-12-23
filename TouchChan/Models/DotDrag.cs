using System.Windows;

namespace TouchChan.Models;

internal enum Direction { None, Up, Down, Left, Right, UpRight, UpLeft, DownLeft, DownRight }

internal sealed class DragSamples
{
    private readonly double[] _distances = new double[8];
    private int _next, _count, _angleNext;
    private double _sum;
    public double Angle { get; private set; }
    public double Mean => _count == 0 ? 0 : _sum / _count;

    // WpfTouch uses the last slot for both samples at wraparound, with single-precision thresholds.
    public bool Fast => Mean > 22.5 &&
        (float)_distances[_next < 1 ? 7 : _next - 1] > 8 &&
        (float)_distances[_next < 2 ? 7 : _next - 2] > 8;

    public void Add(Vector delta)
    {
        var value = double.Hypot(delta.X, delta.Y);
        _sum += value;
        if (_count == 8) _sum -= _distances[_next]; else _count++;
        _distances[_next] = value;
        _next = (_next + 1) % 8;
        double a = VectorAngle(delta);
        _angleNext = (_angleNext + 1) % 10;
        // The angle path bisects the short arc with integer truncation. It
        // restarts on slot wrap and the following slot.
        if (_angleNext < 2) Angle = a;
        else
        {
            int diff = (int)(Angle - a + 180 + 360) % 360 - 180;
            Angle = (int)(a + 360 + .5 * diff) % 360;
        }
    }

    // SCRCMathGetVectorAndDistanceForPoints with zero initial angle. Zero
    // degrees points left. Preserve the special dx=0,dy=0 result of 90.
    public static double VectorAngle(Vector delta)
    {
        double x = -delta.X, y = -delta.Y;
        double a = x == 0 ? 90 : Math.Atan(Math.Abs(y) / Math.Abs(x)) * (180 / Math.PI);
        if (x < 0) return y > 0 ? (90 - a) + 90 : 180 + a;
        return y < 0 ? (90 - a) + 270 : a;
    }

    // Comparisons are ordered. 160, 200 and (245,250) fall through.
    public static Direction ForAngle(double a) => a switch
    {
        > 45 and < 115 => Direction.Up,
        (> -110 and < -70) or (>= 250 and <= 290) => Direction.Down,
        (>= -70 and < -25) or (>= 290 and <= 335) => Direction.DownLeft,
        > 200 and <= 245 => Direction.DownRight,
        > 160 and < 200 => Direction.Right,
        >= 115 and < 160 => Direction.UpRight,
        >= 25 and < 65 => Direction.UpLeft,
        < 25 or > 315 => Direction.Left,
        _ => Direction.None
    };
}

internal sealed class DotDrag(Point down, Point start, double when)
{
    private readonly Point _down = down;
    private readonly Vector _grabOffset = down - start;
    public Point Origin { get; private set; } = start;
    public Point Last { get; private set; } = down;
    public bool Moving { get; private set; }
    public DragSamples History { get; } = new();
    public double Travel => double.Hypot(Last.X - _down.X, Last.Y - _down.Y);

    public void Move(Point point, AssistiveLayout area)
    {
        var diff = point - Last;
        if (diff == default || (!Moving && Math.Abs(diff.X) <= 1 && Math.Abs(diff.Y) <= 1)) return;
        Last = point;
        Moving = true;
        Origin = area.LimitDrag(point - _grabOffset);
        History.Add(diff);
    }

    // A slightly jittery tap is still a tap, until the half-second cutoff.
    public bool IsTap(double now) => !Moving || ((float)Travel < 10 && now - when < .5);
    public Point Release(AssistiveLayout area, DockPosition previous) =>
        History.Fast ? area.Flick(previous, DragSamples.ForAngle(History.Angle))
                     : area.Closest(Origin + area.Radius, true);
}
