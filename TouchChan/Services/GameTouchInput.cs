using System.Drawing;
using System.Windows.Interop;
using R3;
using TouchChan.Input;
using Windows.Win32;
using static TouchChan.Services.WindowsApi;

namespace TouchChan.Services;

/// <summary>A subscription owns both raw input registration and the matching HWND hook.</summary>
internal sealed class GameTouchInput(HwndSource source, Func<nint> inputTarget)
{
    public Observable<TouchAction> Observe(bool tap, bool gestures)
    {
        if (!tap && !gestures) return Observable.Empty<TouchAction>();

        return Observable.Create<TouchAction>(observer =>
        {
            nint game = 0;
            TouchDigitizer? digitizer = null;

            bool CanReceive()
            {
                var current = inputTarget();
                if (digitizer?.Tracking != true)
                {
                    game = current;
                    return game != 0;
                }

                // Finish reading the fingers already down. A focus change cancels the entire gesture.
                if (game != current) game = 0;
                return true;
            }

            void Report(TouchAction action, Point point)
            {
                if (!(action == TouchAction.Tap ? tap : gestures) ||
                    game == 0 || game != inputTarget() || !HitGame(game, point))
                    return;
                if (Send(game, action, point) && action != TouchAction.Tap) observer.OnNext(action);
            }

            try { digitizer = new(source.Handle, CanReceive, p => game != 0 && HitGame(game, p), Report); }
            catch (InvalidOperationException ex)
            {
                observer.OnErrorResume(ex);
                observer.OnCompleted();
                return Disposable.Empty;
            }

            nint Receive(nint hwnd, int message, nint wParam, nint lParam, ref bool handled)
            {
                digitizer.Receive((uint)message, (nuint)wParam, lParam);
                return 0;
            }

            source.AddHook(Receive);
            return Disposable.Create(() =>
            {
                if (!source.IsDisposed) source.RemoveHook(Receive);
                digitizer.Dispose();
            });
        });
    }

    private static bool Send(nint game, TouchAction action, Point point)
    {
        if (action == TouchAction.Space)
        {
            _ = InputSimulator.PressAsync(VirtualKeyCode.Space);
            return true;
        }

        // Moving the cursor may reveal an overlay. Recheck before sending a click or wheel event.
        if (!PInvoke.SetCursorPos(point.X, point.Y) || !HitGame(game, point)) return false;
        if (action is TouchAction.Tap or TouchAction.RightClick) InputSimulator.Click(action == TouchAction.RightClick);
        else InputSimulator.Scroll(action == TouchAction.ScrollUp ? 1 : -1);
        return true;
    }
}
