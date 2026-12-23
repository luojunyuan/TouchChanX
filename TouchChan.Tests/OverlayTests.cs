using System.Windows;

namespace TouchChan.Tests;

internal static class OverlayTests
{
    public static void Run(Action<bool, string> check)
    {
        Docking(check);
        Interaction(check);
        AssistiveTraces.Run(check);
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
            check(layout.Remember(layout.Anchor(dock)) == dock, $"dock round trip on edge {side}");
        }
        var pad = new AssistiveLayout(1024, 768);
        check(pad.Anchor(new()) == new Point(939, 576), "default iPad dock");
        check((pad.ExitPoint(new(500, 100), new(2500, -100)) - new Point(1024, 47.6)).Length < 1e-8, "first edge crossing");
        foreach (var size in new[] { new Size(34, 54), new Size(400, 158), new Size(398, 410), new Size(1280, 720) })
        {
            var area = new AssistiveLayout(size.Width, size.Height);
            var anchor = area.Anchor(new());
            var client = new Rect(size);
            check(client.Contains(new Rect(anchor, new Size(area.Dot, area.Dot))) && client.Contains(area.MenuFrame(anchor)),
                $"dot and menu fit {size}");
        }
    }

    private static void Interaction(Action<bool, string> check)
    {
        List<MenuAction> actions = [];
        var dock = new DockPosition(DockEdge.Right, .5);
        using var settings = new AssistiveSettingsViewModel(new());
        using var model = new AssistiveViewModel(dock, saved => dock = saved, actions.Add, settings.Options.CurrentValue);
        model.Resize(new(600, 400));
        Point Dot() => model.State.Value.Position + model.Layout.Radius;
        Point Target(MenuTarget item) => model.State.Value.Menu.Center(item, model.Frame);
        void Send(PointerPhase phase, Point point) => model.Handle(new(phase, default, point), 1);
        void Tap(Point p)
        {
            Send(PointerPhase.Pressed, p);
            Send(PointerPhase.Released, p);
        }

        Send(PointerPhase.Pressed, Dot());
        Send(PointerPhase.Canceled, Dot());
        check(model.State.Value.Mode == AssistiveMode.Idle && actions.Count == 0, "canceled press has no action");

        var origin = Dot();
        Send(PointerPhase.Pressed, origin);
        model.Handle(new(PointerPhase.Moved, origin, new(40, 220)), 2);
        check(model.State.Value.Mode == AssistiveMode.Dragging && actions.Count == 0, "a delayed drag still moves the dot");
        Send(PointerPhase.Canceled, default);
        check(dock.Side == DockEdge.Left && model.State.Value.Mode == AssistiveMode.Docking, "capture loss snaps without opening");
        model.AnimationEnded();

        Send(PointerPhase.Pressed, Dot());
        Send(PointerPhase.Moved, new(400, -500));
        check(model.State.Value.Mode == AssistiveMode.Docking && dock.Side == DockEdge.Top, "exit drops immediately at the top");
        model.AnimationEnded();
        Send(PointerPhase.Released, new(80, 80));
        check(model.State.Value.Mode == AssistiveMode.Idle, "returning an already dropped finger has no effect");

        var start = Dot();
        Send(PointerPhase.Pressed, start);
        Send(PointerPhase.Released, start + new Vector(2, 0));
        check(model.State.Value.Mode == AssistiveMode.Opening, "tap tolerance");
        model.AnimationEnded();
        Send(PointerPhase.Pressed, Target(MenuPage.Device));
        Send(PointerPhase.Released, Target(MenuPage.Game));
        check(model.State.Value.Page == MenuPage.Game, "selection follows the release cell");
        Tap(Target(MenuAction.Dim));
        check(model.State.Value.IsMenu && actions.SequenceEqual([MenuAction.Dim]), "repeatable actions keep the menu open");
        Tap(Target(MenuPage.Home));
        Tap(Target(MenuAction.Screenshot));
        check(actions.Count == 1 && model.State.Value.Mode == AssistiveMode.Closing, "command waits for close animation");
        model.Resize(new(500, 450));
        model.AnimationEnded();
        check(actions.SequenceEqual([MenuAction.Dim, MenuAction.Screenshot]) && model.State.Value.Mode == AssistiveMode.Idle,
            "resize during close completes the pending command exactly once");

        foreach (var page in new[] { MenuPage.Device, MenuPage.Game, MenuPage.Move })
        {
            var menu = TouchMenus.Default[page];
            check(menu.Items.Single(i => i.IsBack).Image == "BackArrow", $"{page} uses the back arrow");
            check(menu.Items.Single(i => i.IsBack).Target.Equals((MenuTarget)menu.Parent) &&
                  TouchMenus.Default[menu.Parent].Find(page).Center == menu.Entry, $"{page} returns to its origin");
            check(menu.Items.All(i => menu.Items[menu.HitTest(menu.Center(i.Target, model.Frame), model.Frame)] == i),
                $"{page} hit tests match scaled icon centers");
        }
        var options = settings.Options.CurrentValue;
        model.Configure(options with { Locked = true });
        var before = Dot();
        model.Handle(new(PointerPhase.Pressed, before, before), 2);
        model.Handle(new(PointerPhase.Moved, before, before + new Vector(50, 5)), 2.1);
        model.Handle(new(PointerPhase.Released, before, before + new Vector(50, 5)), 2.2);
        check(Dot() == before && model.State.Value.Mode == AssistiveMode.Idle, "locked drag neither moves nor clicks");

        model.Configure(options with { DoubleTap = MenuChoice.Find(MenuPage.Device) });
        Tap(Dot());
        check(model.State.Value.Mode == AssistiveMode.Waiting, "only configured double taps delay the first tap");
        Tap(Dot());
        check(model.State.Value.Page == MenuPage.Device, "double tap opens a chosen page");
        model.AnimationEnded();
        model.Back();
        check(model.State.Value.Page == MenuPage.Home, "back to home");
        model.Close();
        model.AnimationEnded();

        settings.Add.Execute(default);
        settings.Add.Execute(default);
        check(settings.Slots.Value.Length == 8 && !settings.Add.CanExecute(), "top menu caps at eight");
        settings.Slots.Value[0].Assign.Execute(MenuChoice.Find(MenuAction.Dim));
        for (int i = 0; i < 7; i++) settings.Remove.Execute(default);
        var single = settings.Snapshot();
        check(single.Menu is ["Dim"] && !settings.Remove.CanExecute(), "one valid visible shortcut remains");
        using var restored = new AssistiveSettingsViewModel(new AppSettings { Assistive = single });
        model.Configure(restored.Options.CurrentValue);
        Tap(Dot());
        check(actions.Last() == MenuAction.Dim && model.State.Value.Mode == AssistiveMode.Idle, "one item executes immediately");
        settings.Reset.Execute(default);
        check(settings.Options.CurrentValue.Menus == TouchMenus.Default, "reset menu restores game shortcuts");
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
