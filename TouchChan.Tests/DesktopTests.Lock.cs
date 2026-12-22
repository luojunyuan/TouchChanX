using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using Windows.Win32.Foundation;
using static TouchChan.Tests.Program;
using static Windows.Win32.PInvoke;
using static Windows.Win32.UI.WindowsAndMessaging.SET_WINDOW_POS_FLAGS;
using Point = System.Drawing.Point;

namespace TouchChan.Tests;

internal sealed partial class DesktopTests
{
    private static void RefusedLock(MainWindow win)
    {
        // Our own process is always ineligible. Exercise the error UI without needing an elevated fixture.
        var owner = new WindowInteropHelper(win).Handle;
        var cover = new LockWindow(owner, (uint)Environment.ProcessId, () => { });
        try
        {
            cover.Place(new(-18000, -18000, 640, 380));
            cover.FreezeButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(!cover.Frozen && cover.ErrorMessage.IsVisible && cover.FreezeButton.IsEnabled &&
                !cover.UnlockButton.IsEnabled && OwnerOf(new WindowInteropHelper(cover).Handle) == owner,
                "refused freeze leaves controls usable and restores the owner");
            var escape = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(cover), 0, Key.Escape)
                { RoutedEvent = Keyboard.PreviewKeyDownEvent };
            cover.RaiseEvent(escape);
            Check(escape.Handled && cover.Destroyed, "Escape dismisses the lock after a failure");
        }
        finally
        {
            if (!cover.Destroyed) cover.Close();
        }
    }

    private async Task GameLock(MainWindow win, nint game)
    {
        uint pid = ProcessId(game);
        Check(game == FindGame(Self, pid) && pid != Environment.ProcessId, "lock target is the test fixture");
        using var heartbeat = EventWaitHandle.OpenExisting(HeartbeatName(pid));
        var cover = app.Windows.OfType<LockWindow>().Single();
        var handle = new WindowInteropHelper(cover).Handle;
        Check(OwnerOf(handle) == game && (ExtendedStyle(handle) & 0x08040008) == 0,
            "lock is owned, can activate and is not topmost");
        Check(TryBounds(game, out var frame) && TryBounds(handle, out var bounds) && frame == bounds &&
            WindowFromPoint(new(frame.Left + 32, frame.Top + 15)) == handle, "lock covers the title bar too");
        Check(GameSuspension.TryFreeze(handle, (uint)Environment.ProcessId) == null &&
            GameSuspension.TryFreeze(handle, pid) == null, "reject self and mismatched window identities");
        Check(!cover.Frozen && cover.FreezeButton.IsEnabled && !cover.UnlockButton.IsEnabled &&
            cover.CancelButton.IsEnabled && heartbeat.WaitOne(0), "lock blocks input while the game keeps running");
        Shot((FrameworkElement)cover.Content, "lock-small");

        async Task Tap(Button button)
        {
            var center = button.PointToScreen(new(button.ActualWidth / 2, button.ActualHeight / 2));
            await TestTouch.Perform(handle, handle, new Point((int)center.X, (int)center.Y));
            await Task.Delay(160);
        }

        async Task Freeze()
        {
            await Tap(cover.FreezeButton);
            Check(cover.Frozen && OwnerOf(handle) == 0 && !cover.FreezeButton.IsEnabled &&
                cover.UnlockButton.IsEnabled && cover.CancelButton.IsEnabled, "freeze detaches the responsive lock window");
            heartbeat.Reset();
            await Task.Delay(240);
            Check(!heartbeat.WaitOne(0), "the test game stops processing heartbeats");
        }

        await Freeze();
        Shot((FrameworkElement)cover.Content, "frozen-small");
        win.Activate();
        // Stay away longer than Windows' usual hung-window detection interval.
        await Task.Delay(5500);
        await win.Launch(new ExistingGame(Self));
        await Task.Delay(120);
        Check(GetForegroundWindow() == handle && cover.Frozen && !heartbeat.WaitOne(0),
            "return to a frozen game brings its controls forward");
        await Tap(cover.UnlockButton);
        Check(!cover.Frozen && cover.FreezeButton.IsEnabled && !cover.UnlockButton.IsEnabled &&
            OwnerOf(handle) == game && heartbeat.WaitOne(0), "unlock resumes the fixture and restores the owner");

        var scale = System.Windows.Media.VisualTreeHelper.GetDpi(cover).DpiScaleX;
        SetWindowPos(new HWND(game), default, frame.Left, frame.Top, (int)(640 * scale), (int)(360 * scale),
            SWP_NOZORDER | SWP_NOACTIVATE);
        await Task.Delay(420);
        Check(TryBounds(game, out var wide) && TryBounds(handle, out bounds) && bounds == wide,
            "the unlocked cover tracks game frame changes");
        Shot((FrameworkElement)cover.Content, "lock");
        await Freeze();
        Shot((FrameworkElement)cover.Content, "frozen");
        await Tap(cover.CancelButton);
        Check(cover.Destroyed && heartbeat.WaitOne(0), "cancel while frozen resumes the game and closes the cover");
        SetWindowPos(new HWND(game), default, frame.Left, frame.Top, frame.Width, frame.Height, SWP_NOZORDER | SWP_NOACTIVATE);
        await Task.Delay(400);
    }

    private async Task LockOneOfTwo(AssistiveWindow dot, nint game, nint other)
    {
        using var targetPulse = EventWaitHandle.OpenExisting(HeartbeatName(ProcessId(game)));
        using var otherPulse = EventWaitHandle.OpenExisting(HeartbeatName(ProcessId(other)));
        var assist = new WindowInteropHelper(dot).Handle;
        Check(TryClient(game, out var client) && OwnerOf(assist) == game, "lock the selected test game");
        var region = Region(assist);
        await TestTouch.Perform(assist, game, new Point(client.Left + region.Left + region.Width / 2,
            client.Top + region.Top + region.Height / 2));
        await Task.Delay(500);

        async Task Choose(MenuTarget target)
        {
            var item = Find<Border>(dot).Single(x => Equals(x.Tag, target) && x.IsVisible && x.IsHitTestVisible);
            var center = item.PointToScreen(new(item.ActualWidth / 2, item.ActualHeight / 2));
            await TestTouch.Perform(assist, game, new Point((int)center.X, (int)center.Y));
            await Task.Delay(350);
        }

        await Choose(MenuPage.Game);
        await Choose(MenuAction.LockGame);
        var cover = app.Windows.OfType<LockWindow>().Single();
        var handle = new WindowInteropHelper(cover).Handle;
        try
        {
            Check(OwnerOf(handle) == game, "cover belongs to the selected game only");
            cover.FreezeButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            targetPulse.Reset();
            otherPulse.Reset();
            await Task.Delay(380);
            Check(cover.Frozen && !targetPulse.WaitOne(0) && otherPulse.WaitOne(0) &&
                app.Windows.OfType<AssistiveWindow>().Single().IsVisible, "another game keeps running while the selected game is frozen");
            PostMessage(new HWND(handle), WM_CLOSE, default, default);
            await Task.Delay(370);
            Check(cover.Destroyed && targetPulse.WaitOne(0) && app.Windows.OfType<AssistiveWindow>().Count() == 2,
                "closing a frozen cover resumes that game and restores both dots");
        }
        finally
        {
            if (!cover.Destroyed) cover.Close();
        }
    }
}
