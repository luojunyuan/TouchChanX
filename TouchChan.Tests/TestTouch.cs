using System.ComponentModel;
using System.Drawing;
using Windows.Win32;
using Windows.Win32.UI.Input.Pointer;
using Windows.Win32.UI.WindowsAndMessaging;
using static Windows.Win32.UI.Input.Pointer.POINTER_FLAGS;

namespace TouchChan.Tests;

internal static class TestTouch
{
    private static bool _initialized;

    public static async Task Perform(nint overlay, nint game, Point start, Point? end = null,
        int holdMs = 70, int steps = 10, Action? afterHold = null)
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(8)) throw new PlatformNotSupportedException();
        if (PInvoke.WindowFromPoint(start) != overlay || overlay != game && PInvoke.GetForegroundWindow() != game)
            throw new InvalidOperationException("The foreground fixture must own the test point.");
        if (!_initialized && !PInvoke.InitializeTouchInjection(1, TOUCH_FEEDBACK_MODE.TOUCH_FEEDBACK_NONE))
            throw new Win32Exception();
        _initialized = true;

        var point = start;
        const POINTER_FLAGS touching = POINTER_FLAG_INRANGE | POINTER_FLAG_INCONTACT;
        Send(point, touching | POINTER_FLAG_DOWN);
        try
        {
            // Windows cancels synthetic contacts without periodic updates.
            while (holdMs > 80)
            {
                await Task.Delay(50);
                Send(point, touching | POINTER_FLAG_UPDATE);
                holdMs -= 50;
            }
            await Task.Delay(holdMs);
            afterHold?.Invoke();
            if (end is not { } dest) return;
            for (int i = 1; i <= steps; i++)
            {
                point = new(start.X + (dest.X - start.X) * i / steps, start.Y + (dest.Y - start.Y) * i / steps);
                Send(point, touching | POINTER_FLAG_UPDATE);
                await Task.Delay(22);
            }
        }
        finally { Send(point, POINTER_FLAG_UP); }
    }

    [System.Runtime.Versioning.SupportedOSPlatform("windows8.0")]
    private static void Send(Point p, POINTER_FLAGS flags)
    {
        var contact = new POINTER_TOUCH_INFO
        {
            pointerInfo = new() { pointerType = POINTER_INPUT_TYPE.PT_TOUCH, pointerFlags = flags, ptPixelLocation = p },
            touchMask = PInvoke.TOUCH_MASK_CONTACTAREA,
            rcContact = new(p.X - 2, p.Y - 2, p.X + 2, p.Y + 2)
        };
        if (!PInvoke.InjectTouchInput([contact])) throw new Win32Exception();
    }
}
