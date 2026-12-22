using System.Windows;

namespace TouchChan.Tests;

internal static class OverlayTests
{
    public static void Run(Action<bool, string> check)
    {
        Docking(check);
        Interaction(check);
        Battery(check);
    }

    private static void Docking(Action<bool, string> check)
    {
        var layout = new AssistiveLayout(660, 420);
        var saved = System.Text.Json.JsonSerializer.Deserialize("""{"Dock":{"Side":2,"Fraction":0.6}}""",
            SettingsJsonContext.Default.AppSettings)!;
        check(saved.Dock == new DockPosition(DockEdge.Top, .6), "read existing numeric dock settings");
        foreach (var side in Enum.GetValues<DockEdge>())
        {
            var dock = new DockPosition(side, .25);
            check(layout.NearestEdge(layout.Anchor(dock)) == dock, $"dock round trip on edge {side}");
        }
        var tiny = new AssistiveLayout(34, 54);
        check(tiny.Dot == 34 && tiny.Menu == 34 && tiny.Clamp(new(-10, 100)) == new Point(0, 20),
            "dot and menu fit tiny clients");
        check(new AssistiveLayout(34, 34).NearestEdge(new(10, 10)).Fraction == 0, "zero travel has a finite anchor");
    }

    private static void Interaction(Action<bool, string> check)
    {
        List<MenuAction> actions = [];
        var dock = new DockPosition(DockEdge.Right, .5);
        var model = new AssistiveViewModel(dock, saved => dock = saved, actions.Add);
        model.Resize(new(600, 400));
        void Send(PointerPhase phase, MenuTarget? item = null, double x = 0, double y = 0) =>
            model.Handle(new(phase, new(), new(x, y)), true, item);

        Send(PointerPhase.Pressed);
        Send(PointerPhase.Moved, x: -495);
        Send(PointerPhase.Canceled);
        check(dock.Side == DockEdge.Left && model.State.Value.Mode == AssistiveMode.Docking, "capture loss snaps without opening");
        model.AnimationEnded();
        Send(PointerPhase.Pressed);
        Send(PointerPhase.Released, x: 2);
        check(model.State.Value.Mode == AssistiveMode.Opening, "tap tolerance");
        model.AnimationEnded();
        Send(PointerPhase.Pressed, MenuPage.Device);
        Send(PointerPhase.Released, MenuPage.Game);
        check(model.State.Value.Page == MenuPage.Game, "selection follows the release cell");
        Send(PointerPhase.Released, MenuAction.Dim);
        check(model.State.Value.IsMenu && actions.SequenceEqual([MenuAction.Dim]), "repeatable actions keep the menu open");
        Send(PointerPhase.Released, MenuAction.Screenshot);
        check(actions.Count == 1 && model.State.Value.Mode == AssistiveMode.Closing, "command waits for close animation");
        model.Resize(new(500, 450));
        model.AnimationEnded();
        check(actions.SequenceEqual([MenuAction.Dim, MenuAction.Screenshot]) && model.State.Value.Mode == AssistiveMode.Idle,
            "resize during close completes the pending command exactly once");

        foreach (var page in new[] { MenuPage.Device, MenuPage.Game, MenuPage.Move })
        {
            var menu = TouchMenu.For(page);
            check(menu.Items.Single(i => i.IsBack).Glyph == "\uE72B", $"{page} uses the back arrow");
            check(menu.Items.Single(i => i.Cell == Cell.Center).Target.Equals((MenuTarget)menu.Parent) &&
                  TouchMenu.For(menu.Parent).Items.Single(i => i.Cell == menu.Origin).Target.Equals((MenuTarget)page),
                $"{page} returns to its origin");
        }
        check(GameSuspension.TryFreeze(0, 0) == null, "no suspension without a target");
    }

    private static void Battery(Action<bool, string> check)
    {
        var card = new Size(330, 107);
        check(HudWindow.ToastMargin(1280, card, 148).Right == 0 &&
              HudWindow.ToastMargin(768, card, 148).Right == 88 &&
              HudWindow.ToastMargin(480, card, 148).Top > card.Height + 12, "toast clears the battery card on narrow monitors");
        var meter = new BatteryAverage();
        var report = new BatteryReading(BatteryMode.Discharging, 60, 30, 10, FullWh: 50);
        var first = meter.Add(report);
        var second = meter.Add(report with { Watts = 20, TimeLeft = TimeSpan.FromMinutes(97) });
        check(first.TimeLeft == TimeSpan.FromHours(3) && second.Watts == 15 && second.TimeLeft == TimeSpan.FromMinutes(97),
            "average power and system runtime preference");
        var charging = meter.Add(report with { Mode = BatteryMode.Charging, Watts = 25 });
        check(charging.Watts == 25 && charging.TimeLeft == TimeSpan.FromMinutes(48), "charge and discharge averages are isolated");
        var partial = new BatteryViewModel(meter.Add(new(BatteryMode.Discharging, 49)));
        check(partial is { Percent: "49%", Power: "—", Capacity: "—", TimeLeft: "—" }, "no invented battery measurements");
        check(!new BatteryViewModel(new(BatteryMode.Absent)).HasBattery, "desktop without a battery");
        var reading = BatteryMonitor.Read();
        Console.WriteLine($"Power report {reading}");
        check(reading.Percent is null or >= 0 and <= 100 && reading.Watts is null or > 0, "native power reading");
    }
}
