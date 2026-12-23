using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;
using static TouchChan.Tests.Program;
using static Windows.Win32.PInvoke;
using static Windows.Win32.UI.WindowsAndMessaging.SET_WINDOW_POS_FLAGS;
using Point = System.Drawing.Point;

namespace TouchChan.Tests;

internal sealed partial class DesktopTests
{
    internal async Task Overlays()
    {
        var win = (MainWindow)app.MainWindow;
        var vm = (MainWindowViewModel)win.DataContext;
        win.Hide();
        var hwnd = await GameLauncher.OpenAsync(new StartGame(vm.Home.SelectedGame.Value!.Snapshot()), CancellationToken.None);
        try
        {
            await Task.Delay(350);
            RaiseFixture(hwnd);
            await Task.Delay(160);
            TryClient(hwnd, out var baseClient);
            Check(WindowFromPoint(new(baseClient.Left + 5, baseClient.Top + 6)) == hwnd, "fixture visible for the baseline sample");
            var testDc = GetDC(default);
            var before = GetPixel(testDc, baseClient.Left + 5, baseClient.Top + 6).Value;
            Console.WriteLine($"Initial pixel 0x{before:X}");
            ReleaseDC(default, testDc);
            win.Show();
            vm.Home.LaunchSelectedGameCommand.Execute(default);
            await Task.Delay(850);
            var dot = app.Windows.OfType<AssistiveWindow>().Single();
            var hud = app.Windows.OfType<HudWindow>().Single();
            RaiseFixture(hwnd);
            await Task.Delay(100);
            var assist = new WindowInteropHelper(dot).Handle;
            var display = new WindowInteropHelper(hud).Handle;
            Check(OwnerOf(assist) == hwnd && (ExtendedStyle(assist) & 8) == 0, "owned non-topmost");
            Console.WriteLine($"HUD style 0x{ExtendedStyle(display):X} dot 0x{ExtendedStyle(assist):X}");
            TryBounds(assist, out var actual); TryClient(hwnd, out var client);
            Console.WriteLine($"Client {client} overlay {actual} region {Region(assist)}");
            Check(actual == client && Region(assist).Width is > 30 and < 265, "client and small region");
            Check(TryBounds(display, out var monitor) && monitor == Display(hwnd), "HUD on game monitor");
            var pt = new Point(client.Left + 36, client.Top + 40);
            Console.WriteLine($"Fixture {hwnd}, foreground {GetForegroundWindow()}, point {WindowFromPoint(pt)}, HUD {display}, dot {assist}");
            Check(WindowFromPoint(pt) == hwnd, "HUD click-through");
            Check(!HitGame(hwnd, new Point(client.Left - 1, client.Top)), "outside client ignored");
            var dc = GetDC(default);
            var pixel = GetPixel(dc, pt.X, pt.Y).Value;
            Console.WriteLine($"Battery plate 0x{GetPixel(dc, monitor.Right - 100, monitor.Top + 56).Value:X}");
            ReleaseDC(default, dc);
            Console.WriteLine($"Client pixel 0x{pixel:X}, expected 0xA27E18");
            Check(pixel == before && pixel == 0xA27E18, "DWM transparency");
            Check((ExtendedStyle(display) & 0x8080028) == 0x8080028, "non-activating transparent topmost HUD");
            Shot((FrameworkElement)dot.Content, "dot");
            var dotRect = Region(assist);
            var atDot = new Point(client.Left + dotRect.Left + dotRect.Width / 2, client.Top + dotRect.Top + dotRect.Height / 2);
            GetCursorPos(out var old);
            try
            {
                if (Environment.GetEnvironmentVariable("TOUCHCHAN_TEST_MOUSE") == "1")
                {
                    Check(WindowFromPoint(pt) == hwnd && SetCursorPos(pt.X, pt.Y), "fixture is visible");
                    await Task.Delay(50);
                    if (!GetCursorPos(out var pos) || WindowFromPoint(pos) != hwnd || Math.Abs(pos.X - pt.X) > 3 || Math.Abs(pos.Y - pt.Y) > 3)
                        throw new InvalidOperationException("Test surface was covered or cursor in use");
                    InputSimulator.Click(false);
                    await Task.Delay(170);
                    Check(hud.IsVisible && WindowText(hwnd) == "clicked", "real mouse click reaches test game");
                }
                await TestTouch.Perform(hwnd, hwnd, pt);
                await Task.Delay(350);
                Check(hud.IsVisible && WindowText(hwnd) is "touched" or "clicked", "touch reaches game through HUD");
                Check(WindowFromPoint(atDot) == assist, "dot hit testing");
                Console.WriteLine($"Focus {GetForegroundWindow()} vs {hwnd}, receiver {WindowFromPoint(pt)}");
                Check(HitGame(hwnd, pt) && !HitGame(hwnd, atDot), "only the foreground game receives gestures");
                await TestTouch.Perform(assist, hwnd, atDot);
                await Task.Delay(750);
                Check(dot.BlocksGame && !dot.Animating, "Windows touch opens menu and stops rendering");
                Shot((FrameworkElement)dot.Content, "menu");
                Check(dot.BlocksGame && WindowFromPoint(pt) == assist && !HitGame(hwnd, pt), "menu expanded to client");
                var outside = new Point(client.Left + 5, client.Top + 6);
                var screen = GetDC(default);
                var pane = GetPixel(screen, outside.X, outside.Y).Value;
                ReleaseDC(default, screen);
                Console.WriteLine($"Outside menu {outside}, sample 0x{pane:X}, expected 0x{before:X}");
                Check(before == pane, "interactive glass transparency");
                Point MenuPoint(MenuTarget action)
                {
                    var center = dot.PointToScreen(dot.MenuCenter(action));
                    return new Point((int)center.X, (int)center.Y);
                }
                async Task ClickMenu(MenuTarget action)
                {
                    await TestTouch.Perform(assist, hwnd, MenuPoint(action));
                    await Task.Delay(action is MenuPage ? 690 : 225);
                }
                await TestTouch.Perform(assist, hwnd, MenuPoint(MenuPage.Device), MenuPoint(MenuPage.Game));
                await Task.Delay(690);
                Check(MenuPoint(MenuPage.Move) != default, "slide from Device and release on Game");
                Shot((FrameworkElement)dot.Content, "submenu");
                await ClickMenu(MenuPage.Move);
                Shot((FrameworkElement)dot.Content, "move");
                await ClickMenu(MenuPage.Game);
                await ClickMenu(MenuAction.Dim);
                var shadeDc = GetDC(default);
                var shaded = GetPixel(shadeDc, outside.X, outside.Y).Value;
                ReleaseDC(default, shadeDc);
                Check(shaded > 0 && shaded < pixel, "game dimming");
                await ClickMenu(MenuAction.Brighten);
                await ClickMenu(MenuAction.Dim);
                await ClickMenu(MenuAction.LockGame);
                await Task.Delay(230);
                Check(dot.Destroyed, "lock releases the previous owned dot");
                await GameLock(win, hwnd);
                dot = app.Windows.OfType<AssistiveWindow>().Single();
                assist = new WindowInteropHelper(dot).Handle;
                Check(!dot.BlocksGame && WindowFromPoint(pt) == hwnd && WindowFromPoint(atDot) == assist,
                    "restored dot returns to the original anchor");
                var restoredDc = GetDC(default);
                try { Check(GetPixel(restoredDc, pt.X, pt.Y).Value == before, "lock clears any previous game dimming"); }
                finally { ReleaseDC(default, restoredDc); }
                await TestTouch.Perform(assist, hwnd, atDot);
                await Task.Delay(400);
                await TestTouch.Perform(assist, hwnd, new Point(client.Left + 4, client.Top + 4));
                await Task.Delay(430);
                Check(!dot.BlocksGame && WindowFromPoint(pt) == hwnd, "menu dismiss and reclip");
                CheckDotShape(dot, true);
                var modifiers = System.Windows.Input.Keyboard.Modifiers;
                var dragging = TestTouch.Perform(assist, hwnd, atDot, new Point(client.Left + 122, client.Top + 200),
                    holdMs: 550, afterHold: () =>
                    {
                        Check(System.Windows.Input.Keyboard.Modifiers == modifiers && Region(assist) == dotRect,
                            "a stationary press keeps the dot clipped and leaves modifiers unchanged");
                    });
                await Task.Delay(650);
                Check(dot.BlocksGame && WindowFromPoint(pt) == assist, "dragging");
                await dragging;
                await Task.Delay(380);
                double scale = System.Windows.Media.VisualTreeHelper.GetDpi(dot).DpiScaleX;
                Check(Math.Abs(Region(assist).Left - 9 * scale) <= 2 && !dot.BlocksGame, "snap to left");
                var left = Region(assist);
                var from = new Point(client.Left + left.Left + left.Width / 2, client.Top + left.Top + left.Height / 2);
                await TestTouch.Perform(assist, hwnd, from, new Point(client.Left + client.Width / 2, client.Top + 30), steps: 24);
                await Task.Delay(380);
                Console.WriteLine($"Docked at {Region(assist)}, client {client}, scale {scale}");
                Check(!dot.BlocksGame && Math.Abs(Region(assist).Top - 10 * scale) <= 2 && Region(assist).Left > 0, "Windows touch drag snaps to top");
            }
            finally { if (Environment.GetEnvironmentVariable("TOUCHCHAN_TEST_MOUSE") == "1") SetCursorPos(old.X, old.Y); }
            var battery = Find<BatteryPanel>(hud).Single();
            Check(battery.IsVisible && battery.DataContext is BatteryViewModel, "live battery stream");
            Shot((FrameworkElement)hud.Content, "battery", battery);
            hud.Gesture(TouchAction.Space);
            await Task.Delay(345);
            var toast = Find<GestureToast>(hud).Single();
            Check(toast.TranslatePoint(new(0, 0), hud).Y is >= 18 and <= 22 && toast.Opacity == 1, "toast settles at monitor top");
            Shot((FrameworkElement)hud.Content, "hud");
            await Task.Delay(1100);
            hud.Gesture(TouchAction.ScrollDown);
            await Task.Delay(620);
            Check(hud.Animating && toast.Opacity == 1 && Find<TextBlock>(toast).Any(x => x.Text == Strings.ScrollDown),
                "new gesture replaces the message and restarts its timeout");
            SetWindowPos(new HWND(hwnd), default, 115, 114, 680, 510, SWP_NOZORDER | SWP_NOACTIVATE); await Task.Delay(460);
            Check(TryClient(hwnd, out client) && TryBounds(assist, out actual) && client == actual, "move and resize");
            win.Close();
            Check(!win.IsVisible, "hide when attached");
            using var second = StartSecondInstance(signal);
            await second.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(6)); await Task.Delay(300);
            Check(second.ExitCode == 0 && win.IsVisible && ReferenceEquals(win, app.MainWindow), "same process reactivation");
            vm.Home.Battery.Value = false; await Task.Delay(780);
            Check(!hud.IsVisible, "live tool change");
            vm.Home.LaunchSelectedGameCommand.Execute(default);
            await Task.Delay(300);
            Check(ReferenceEquals(dot, app.Windows.OfType<AssistiveWindow>().Single()) && vm.Home.Activity.Value == GameActivity.Attached, "return to running game keeps overlay");
            hud.Gesture(TouchAction.RightClick);
            await Task.Delay(340);
            Check(hud.IsVisible && hud.Animating && WindowFromPoint(new(client.Left + 12, client.Top + 12)) != display, "gesture without battery");
            await Task.Delay(1850);
            Check(!hud.IsVisible && !hud.Animating, "feedback fades and hides HUD");
            ShowWindowAsync(new HWND(hwnd), SHOW_WINDOW_CMD.SW_MINIMIZE); await Task.Delay(500);
            Check(!dot.IsVisible, "minimize");
            ShowWindowAsync(new HWND(hwnd), SHOW_WINDOW_CMD.SW_RESTORE); await Task.Delay(500);
            Check(dot.IsVisible, "restore");
        }
        finally
        {
            foreach (var cover in app.Windows.OfType<LockWindow>().ToArray()) cover.Close();
            PostMessage(new HWND(hwnd), WM_CLOSE, default, default);
        }
        await WaitForDots(0);
        Check(!app.Windows.OfType<HudWindow>().Any(h => h.IsVisible), "clean up on exit");
        var saved = AppSettings.Load(fileName);
        Check(!saved.Tools.Battery && saved.ExternalLauncherPath == Self && saved.ExternalLauncherArgs == "--relay {GamePath}", "save preferences");
        vm.Home.ExternalCommand.Execute(default);
        vm.Home.LaunchSelectedGameCommand.Execute(default);
        CheckSplash(new WindowInteropHelper(win).Handle);
        win.Close();
        Check(!win.IsVisible && vm.Home.Busy.Value, "hide while launcher is opening");
        for (int i = 0; i < 60 && vm.Home.Busy.Value; ++i) await Task.Delay(100);
        var via = WindowsApi.FindGame(Self);
        try
        {
            var owned = app.Windows.OfType<AssistiveWindow>().Single();
            Check(IsWindow(new HWND(via)) && OwnerOf(new WindowInteropHelper(owned).Handle) == via && !win.IsVisible,
                "external launcher starts separate test game with hidden library");
            win.Reveal();
        }
        finally { if (via != 0) PostMessage(new HWND(via), WM_CLOSE, default, default); }
        await WaitForDots(0);
        Check(!app.Windows.OfType<HudWindow>().Any(h => h.IsVisible), "cleanup after external launch");
    }
}
