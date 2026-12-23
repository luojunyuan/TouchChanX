using System.Diagnostics;
using System.Windows;
using static TouchChan.Tests.Program;

namespace TouchChan.Tests;

internal sealed partial class DesktopTests
{
    // Exercise the retained visual updates without a game, GPU synchronization or a frame-rate cap.
    private static void MeasureAssistiveUpdates()
    {
        var layout = new AssistiveLayout(1024, 768);
        var anchor = layout.Anchor(new());
        var bounds = new Rect(anchor, new Size(layout.Dot, layout.Dot));
        var frame = layout.MenuFrame(anchor);
        var ball = new BallVisual();
        var panel = new PanelVisual();
        var menu = TouchMenus.Default[MenuPage.Home];
        var game = TouchMenus.Default[MenuPage.Game];
        var style = new DotStyle(false);
        Measure("drag", i => ball.Update(new Rect(i % 800, i % 600, 76, 76), style, 0));
        Measure("open", i => panel.Update(new(bounds, frame, style, menu, AssistiveMotion.Classic(i % 61 / 100d))));
        Measure("page", i => panel.Update(new(bounds, frame, style, game, Previous: menu, PageTime: i % 61 / 100d)));
        Check(ball.Children.Count == 2 && panel.Children.Count == 2, "retained visuals stay bounded after repeated updates");
    }

    private static void Measure(string operation, Action<int> update)
    {
        const int iterations = 3660;
        for (int i = 0; i < 610; i++) update(i);
        long before = GC.GetAllocatedBytesForCurrentThread();
        long start = Stopwatch.GetTimestamp();
        for (int i = 0; i < iterations; i++) update(i);
        var elapsed = Stopwatch.GetElapsedTime(start);
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Console.WriteLine($"Visual {operation}: {elapsed.TotalMicroseconds / iterations:F2} us, " +
            $"{bytes / (double)iterations:F2} allocated bytes per update. No GPU or input time included.");
    }
}
