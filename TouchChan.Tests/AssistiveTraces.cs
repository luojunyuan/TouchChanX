using System.Globalization;
using System.IO;
using System.Windows;

namespace TouchChan.Tests;

// Replay the independent WpfTouch fixtures, including their original edge numbering.
internal static class AssistiveTraces
{
    private static readonly DockEdge[] Edges = [DockEdge.Top, DockEdge.Bottom, DockEdge.Left, DockEdge.Right];
    private static string _where = "";

    private static void Expect(bool passed, string description)
    {
        if (!passed) throw new InvalidOperationException($"{_where}: {description}");
    }

    private static void Near(double actual, double expected, double tolerance = 1e-8) =>
        Expect(Math.Abs(actual - expected) <= tolerance, $"{actual:R} != {expected:R}");
    private static void Same(Point value, double x, double y) =>
        Expect(value.X == x && value.Y == y, $"got {value}, expected {x},{y}");
    private static double D(string value) => double.Parse(value, CultureInfo.InvariantCulture);
    private static int Arithmetic(string dir)
    {
        int total = 0;
        IEnumerable<double[]> Rows(string name)
        {
            int row = 0;
            foreach (var line in File.ReadLines(Path.Combine(dir, name + ".csv")).Skip(1))
            {
                total++; _where = name + " " + (++row);
                yield return line.Split(',').Select(D).ToArray();
            }
            Console.WriteLine($"  {name} {row}");
        }
        foreach (var r in Rows("angle")) Near((int)DragSamples.ForAngle(r[0]), r[1], 0);
        foreach (var r in Rows("closest"))
            Same(new AssistiveLayout(r[0], r[1], r[2]).Closest(new(r[3], r[4]), r[5] != 0), r[6], r[7]);
        foreach (var r in Rows("flick"))
        {
            var area = new AssistiveLayout(r[0], r[1], r[2]);
            var saved = new DockPosition(Edges[(int)r[3] - 1], r[4]);
            var dirn = DragSamples.ForAngle(r[5]);
            Near((int)dirn, r[6], 0);
            Same(area.RestoreRaw(saved), r[7], r[8]);
            Same(area.Flick(saved, dirn), r[9], r[10]);
        }
        var history = new DragSamples();
        var surface = new AssistiveLayout(390, 844, 60);
        foreach (var r in Rows("samples"))
        {
            if (r[1] == 1) history = new();
            var v = new Vector(r[2], r[3]);
            history.Add(v);
            Near(DragSamples.VectorAngle(v), r[4]); Near(v.Length, r[5]); Near(history.Angle, r[6]);
            Near(history.Mean, r[7]); Near(history.Fast ? 1 : 0, r[8], 0);
            var d = DragSamples.ForAngle(history.Angle);
            Near((int)d, r[9], 0);
            Same(history.Fast ? surface.Flick(new DockPosition(DockEdge.Right, .68), d) : surface.Closest(new(134.5, 388.25), true), r[10], r[11]);
        }
        return total;
    }

    public static void Run(Action<bool, string> check)
    {
        var research = Path.Combine(AppContext.BaseDirectory, "Fixtures");
        int count = Arithmetic(Path.Combine(research, "iOS18/MathCheck"));
        _where = "fixtures";
        Expect(count >= 6548, "incomplete suite");
        foreach (var line in File.ReadLines(Path.Combine(research, "Layout/centers.tsv")).Skip(1))
        {
            var f = line.Split('\t');
            int n = int.Parse(f[0].Split('-')[1]);
            var points = TouchMenu.Anchors(n, f[0].StartsWith("device") || f[0].StartsWith("hardware"));
            Expect(points.Contains(new Point(D(f[2]), D(f[3]))), line);
        }
        var trace = Path.Combine(research, "QuartzCore.csv");
        int traces = 0;
        foreach (var line in File.ReadLines(trace))
        {
            var cols = line.Split(',');
            if (cols.Length >= 3 && int.TryParse(cols[0], out int mode) && mode is 1 or 2)
            {
                traces++;
                Near(AssistiveMotion.Classic(D(cols[1]) / 1000, mode == 2), D(cols[2]), .00003);
            }
        }
        Expect(traces == 1222, "missing QuartzCore trace");
        Near(AssistiveMotion.Ease(0), 0); Near(AssistiveMotion.Ease(.5), .5, .000001); Near(AssistiveMotion.Ease(1), 1);
        check(true, $"WpfTouch {count} docking samples, menu anchors and {traces} QuartzCore frames");
    }
}
