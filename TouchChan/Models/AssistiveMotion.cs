using System.Windows;

namespace TouchChan.Models;

// Durations are in seconds. TouchChan.Tests replays the WpfTouch QuartzCore trace at 1 ms intervals.
internal static class AssistiveMotion
{
    public const double Dock = .22, Idle = 4, Dim = .5, Reveal = .15;
    public const double ClassicOpen = .61, Page = .61, Guard = .35, Close = .35, PageGuard = .18;

    public static double Ease(double t) => Bezier(t, .42, 0, .58, 1);

    public static double Classic(double seconds, bool child = false)
    {
        if (seconds >= ClassicOpen) return 1;
        double u = Bezier(seconds / ClassicOpen, .2449, child ? .2449 : .033673, .7551, .98469);
        return Critical(Math.Sqrt(300.0 / .5) * ClassicOpen * u);
    }

    private static double Critical(double u) => 1 - (1 + u) * Math.Exp(-u);

    // Solve x(s) = t before evaluating y(s). All input curves are monotone in x.
    public static double Bezier(double t, double x1, double y1, double x2, double y2)
    {
        if (t <= 0 || t >= 1) return Math.Clamp(t, 0, 1);
        static double Cubic(double s, double p, double q) =>
            s * (3 * (1 - s) * ((1 - s) * p + s * q) + s * s);
        double a = 0, b = 1;
        for (int i = 0; i < 24; i++)
        {
            double s = (a + b) * .5;
            if (Cubic(s, x1, x2) < t) a = s; else b = s;
        }
        return Cubic((a + b) * .5, y1, y2);
    }

    public static Point Between(Point a, Point b, double t) => a + (b - a) * t;
}
