using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Avaron.UI.Xaml.Controls;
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
    internal async Task Activity()
    {
        var win = (MainWindow)app.MainWindow;
        var home = ((MainWindowViewModel)win.DataContext).Home;
        var root = (FrameworkElement)win.Content;
        var launch = (Button)Find<HomePage>(root).Single().FindName("LaunchButton");
        bool Shows(string label) => System.Windows.Automation.AutomationProperties.GetName(launch) == label &&
            Find<TextBlock>(launch).Any(t => t.Text == label);
        async Task Expect(string label)
        {
            for (var i = 0; i < 60 && !Shows(label); i++) await Task.Delay(50);
            Check(Shows(label), $"launch button displays {label}");
        }

        await Expect(Strings.HomeLaunch);
        for (int i = 0; i < 2; i++)
        {
            var library = new WindowInteropHelper(win).Handle;
            using var splash = new GameSplash(library);
            splash.Show();
            CheckSplash(library);
        }
        Check(FindSplash() == 0, "splash can be shown and disposed repeatedly in the same process");
        RefusedLock(win);
        var first = home.GameItems[0];
        Check(first.LastPlayedAt.Value == null && home.GameSummary.Value == Strings.NeverPlayed,
            "no history before starting a game");
        var hud = app.Windows.OfType<HudWindow>().Single();
        var battery = Find<BatteryPanel>(hud).Single();
        Check(hud.IsVisible && battery.IsVisible && TryBounds(new WindowInteropHelper(hud).Handle, out var display) &&
              display == Display(new WindowInteropHelper(win).Handle), "battery on launcher display before any game");
        home.Battery.Value = false;
        Check(!hud.IsVisible, "battery can be disabled without a game");
        home.Battery.Value = true;
        Check(battery.IsVisible, "battery appears immediately when enabled");
        using var external = Process.Start(new ProcessStartInfo(Self)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            ArgumentList = { "--fixture" }
        })!;
        try
        {
            await Expect(Strings.AttachGame);
            Check(first.LastPlayedAt.Value == null && home.GameSummary.Value == Strings.Running,
                "detection alone does not record a play date");
            var target = FindGame(Self);
            Check(target != 0 && ProcessId(target) == external.Id &&
                  !app.Windows.OfType<AssistiveWindow>().Any(), "external window detected before attachment");
            Shot(root, "attach");
            home.SelectedGame.Value = home.GameItems[1];
            await Expect(Strings.HomeLaunch);
            home.SelectedGame.Value = home.GameItems[0];
            await Expect(Strings.AttachGame);
            // A missing third-party launcher must not prevent attaching to an existing game.
            home.GameItems[0].External.Value = true;
            launch.Command.Execute(null);
            Check(FindSplash() == 0, "attach skips splash");
            await Expect(Strings.ReturnGame);
            Check(first.LastPlayedAt.Value == external.StartTime.ToUniversalTime(), "attach records actual process start time");
            var overlay = app.Windows.OfType<AssistiveWindow>().Single();
            Check(OwnerOf(new WindowInteropHelper(overlay).Handle) == target, "attached to original window");
            Shot(root, "return");
            ShowWindowAsync(new HWND(target), SHOW_WINDOW_CMD.SW_MINIMIZE);
            await Task.Delay(400);
            Check(IsIconic(new HWND(target)) && Shows(Strings.ReturnGame) && battery.IsVisible, "minimizing a game keeps the battery visible");
            launch.Command.Execute(null);
            Check(FindSplash() == 0, "return skips splash");
            await Task.Delay(400);
            Check(first.LastPlayedAt.Value == external.StartTime.ToUniversalTime() &&
                AppSettings.Load(fileName).Games[0].LastPlayedAt == first.LastPlayedAt.Value,
                "return preserves the saved play date");
            Check(!IsIconic(new HWND(target)) && ReferenceEquals(overlay, app.Windows.OfType<AssistiveWindow>().Single()),
                "return restores same game and overlay");
            var bounds = CheckDotShape(overlay, true);
            Shot((FrameworkElement)overlay.Content, "dot");
            await Task.Delay(4700);
            Check(overlay.Content is AssistiveSurface { Dimmed: true, Animating: false }, "idle fade completes and releases the frame clock");
            Shot((FrameworkElement)overlay.Content, "dimmed");
            var owner = new WindowInteropHelper(overlay).Handle;
            var vm = (MainWindowViewModel)win.DataContext;
            RaiseFixture(target);
            Check(TryClient(target, out var client), "client for drag and double tap");
            var atDot = new Point(client.Left + bounds.Left + bounds.Width / 2, client.Top + bounds.Top + bounds.Height / 2);
            await TestTouch.Perform(target, target, new Point(client.Left + 36, client.Top + 40));
            await Task.Delay(250);
            var original = Region(owner);
            await TestTouch.Perform(owner, target, atDot, new Point(client.Right + 10, atDot.Y), steps: 16);
            await Task.Delay(370);
            Check(!overlay.BlocksGame && !overlay.Animating && Region(owner).Left == original.Left &&
                  !overlay.AreAnyTouchesCaptured, "drag out of client releases capture and snaps at the crossed edge");
            bounds = CheckDotShape(overlay, true);
            atDot = new Point(client.Left + bounds.Left + bounds.Width / 2, client.Top + bounds.Top + bounds.Height / 2);
            vm.Dot.ReduceMotion.Value = true;
            vm.Dot.DoubleTap.Value = nameof(MenuPage.Device);
            await TestTouch.Perform(owner, target, atDot);
            await Task.Delay(45);
            await TestTouch.Perform(owner, target, atDot);
            await Task.Delay(180);
            Check(overlay.BlocksGame && !overlay.Animating && overlay.MenuCenter(MenuAction.TaskView) != default,
                "double tap opens Device immediately with reduced motion");
            Shot((FrameworkElement)overlay.Content, "device");
            overlay.VolumeChanged(.65);
            Shot((FrameworkElement)overlay.Content, "volume");
            await TestTouch.Perform(owner, target, new Point(client.Left + 4, client.Top + 4));
            await Task.Delay(140);
            Check(!overlay.BlocksGame && !overlay.Animating, "instant close returns the idle hit region");
            vm.Dot.ReduceMotion.Value = false;
            vm.Dot.DoubleTap.Value = "";
            var right = new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0,
                System.Windows.Input.MouseButton.Right) { RoutedEvent = UIElement.MouseRightButtonUpEvent };
            ((FrameworkElement)overlay.Content).RaiseEvent(right);
            await Task.Delay(300);
            var settings = Find<SettingsPage>(root).Single();
            var customize = (SettingsExpander)settings.FindName("TouchOptions");
            Check(customize.IsExpanded && win.IsVisible, "right-click dot opens settings directly");
            customize.IsExpanded = false;
            ((ScrollViewer)settings.FindName("SettingsList")).ScrollToTop();
            await Task.Delay(240);
            var shape = Find<ToggleSwitch>(root).Single(b =>
                System.Windows.Automation.AutomationProperties.GetName(b) == Strings.LegacyDot);
            Check(shape.IsOn == false, "classic style defaults to off");
            Shot(root, "appearance");
            shape.SetCurrentValue(ToggleSwitch.IsOnProperty, true);
            await Task.Delay(480);
            Shot(root, "appearance-square");
            Shot((FrameworkElement)overlay.Content, "dot-square");
            Check(CheckDotShape(overlay, false) == bounds, "live switch preserves size and location");
            Check(AppSettings.Load(fileName).LegacyDot, "shape saved without saving launcher");
            ((MainWindowViewModel)win.DataContext).Back();
            await Task.Delay(160);
            launch = (Button)Find<HomePage>(root).Single().FindName("LaunchButton");
            await TwoGames(win, home, target, overlay);
        }
        finally
        {
            external.CloseMainWindow();
            await external.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5));
        }
        using var restarted = Process.Start(new ProcessStartInfo(Self)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            ArgumentList = { "--fixture" }
        })!;
        try
        {
            await Expect(Strings.AttachGame);
            await Task.Delay(450);
            Check(Shows(Strings.AttachGame) && !app.Windows.OfType<AssistiveWindow>().Any(w => w.IsVisible),
                "a different process needs explicit attachment even after a quick restart");
        }
        finally
        {
            restarted.CloseMainWindow();
            await restarted.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5));
        }
        await Expect(Strings.HomeLaunch);
        Check(hud.IsVisible && battery.IsVisible, "battery survives game exit");
        home.GameItems[0].External.Value = false;
        var request = new ExistingGame(home.GameItems[0].Path);
        var lastPlayed = first.LastPlayedAt.Value;
        await win.Launch(request);
        Check(lastPlayed != null && first.LastPlayedAt.Value == lastPlayed, "stale attach preserves history");
        Check(await GameLauncher.OpenAsync(request, CancellationToken.None) == 0, "stale attach never starts a new game");
        var unavailable = Path.GetFullPath(Path.Combine(output, $"{Guid.NewGuid():N}.exe"));
        using (File.Open(unavailable, new FileStreamOptions
        {
            Mode = FileMode.CreateNew,
            Access = FileAccess.Write,
            Share = FileShare.None,
            Options = FileOptions.DeleteOnClose
        }))
        {
            bool failed = false;
            try { await win.Launch(new StartGame(new GameEntry(unavailable, "Locked"))); }
            catch (System.ComponentModel.Win32Exception) { failed = true; }
            Check(failed && FindSplash() == 0, "failed process creation cleans up the splash");
            Check(first.LastPlayedAt.Value == lastPlayed, "failed launch leaves history intact");
        }
        launch.Command.Execute(null);
        try
        {
            CheckSplash(new WindowInteropHelper(win).Handle);
            await Task.Delay(90);
            Check(TryBounds(FindSplash(), out var logo), "splash remains visible during launch");
            var dc = GetDC(default);
            try
            {
                var middle = GetPixel(dc, logo.Left + logo.Width / 2, logo.Top + logo.Height / 2).Value;
                var edge = GetPixel(dc, logo.Left + logo.Width / 20, logo.Top + logo.Height / 2).Value;
                Check((middle & 255) is >= 210 and <= 250 && (edge & 255) is >= 95 and <= 135, "splash logo is drawn");
            }
            finally { ReleaseDC(default, dc); }
            await Expect(Strings.ReturnGame);
            Check(FindSplash() == 0, "game startup dismisses splash");
            Check(first.LastPlayedAt.Value > lastPlayed, "a newly launched process updates history");
            Check(app.Windows.OfType<AssistiveWindow>().Count() == 1, "launched by TouchChan");
            var overlay = app.Windows.OfType<AssistiveWindow>().Single();
            CheckDotShape(overlay, false);
            ((MainWindowViewModel)win.DataContext).Dot.LegacyDot.Value = false;
            CheckDotShape(overlay, true);
        }
        finally
        {
            var game = FindGame(Self);
            if (game != 0) PostMessage(new HWND(game), WM_CLOSE, default, default);
        }
        await Expect(Strings.HomeLaunch);
    }

    private async Task TwoGames(MainWindow win, HomePageViewModel home, nint first, AssistiveWindow dot)
    {
        // Copy just the test apphost. Both executables resolve the same test assembly in this directory.
        var path = Path.Combine(AppContext.BaseDirectory, $"TouchChan.Fixture.{Guid.NewGuid():N}.exe");
        File.Copy(Self, path);
        try
        {
            using var other = Process.Start(new ProcessStartInfo(path)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                ArgumentList = { "--fixture" }
            })!;
            try
            {
                home.AddBunchGamesCommand.Execute([path]);
                for (var i = 0; i < 60 && FindGame(path) == 0; ++i) await Task.Delay(50);
                var second = FindGame(path);
                Check(second != 0 && second != first && ProcessId(second) == other.Id, "second fixture has its own executable path");
                var display = Display(first);
                var width = Math.Min(680, display.Width / 2 - 24);
                SetWindowPos(new HWND(first), default, display.Left + 12, display.Top + 50, width, 550, SWP_NOACTIVATE);
                SetWindowPos(new HWND(second), default, display.Left + width + 24, display.Top + 50, width, 550, SWP_NOACTIVATE);
                RaiseFixture(first);
                RaiseFixture(second);
                await win.Launch(new ExistingGame(home.SelectedGame.Value!.Path));
                await Task.Delay(350);
                var dots = app.Windows.OfType<AssistiveWindow>().ToArray();
                nint Owner(AssistiveWindow window) => OwnerOf(new WindowInteropHelper(window).Handle);
                Check(dots.Length == 2 && dots.Contains(dot) && Owner(dot) == first &&
                    dots.Any(d => d.IsVisible && Owner(d) == second) && app.Windows.OfType<HudWindow>().Single().IsVisible,
                    "two independent dots and one shared HUD");

                async Task Focus(nint target, nint background)
                {
                    TryClient(target, out var client);
                    var point = new Point(client.Left + 28, client.Top + 42);
                    await TestTouch.Perform(target, target, point);
                    await Task.Delay(200);
                    TryClient(background, out var otherClient);
                    Check(HitGame(target, point) && !HitGame(target, new(client.Left + 28, client.Top - 8)) &&
                        !HitGame(background, new(otherClient.Left + 28, otherClient.Top + 42)),
                        "only the foreground client accepts input, excluding caption and other game");
                }
                await Focus(second, first);
                await LockOneOfTwo(dots.Single(d => Owner(d) == second), second, first);
                home.SelectedGame.Value = home.GameItems[0];
                Check(home.LaunchLabel.Value == Strings.ReturnGame, "first game remains attached");
                await Focus(first, second);
                home.SelectedGame.Value = home.GameItems.Last();
                Check(home.LaunchLabel.Value == Strings.ReturnGame, "second game remains attached");
                home.SelectedGame.Value = home.GameItems[0];
                win.Close();
            }
            finally
            {
                other.CloseMainWindow();
                await other.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5));
            }
            await WaitForDots(1);
            Check(!win.IsVisible && app.Windows.OfType<AssistiveWindow>().Single() == dot && dot.IsVisible &&
                app.Windows.OfType<HudWindow>().Single().IsVisible, "closing one game leaves the other active with the library hidden");
            win.Reveal();
        }
        finally { File.Delete(path); }
    }
}
