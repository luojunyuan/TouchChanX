using System.Drawing;
using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.System.Threading;
using Windows.Win32.UI.WindowsAndMessaging;

namespace TouchChan.Services;

/// <summary>Window discovery and screen-space geometry. Rectangles use physical pixels.</summary>
internal static class WindowsApi
{
    internal static uint ProcessId(nint hwnd)
    {
        PInvoke.GetWindowThreadProcessId(new HWND(hwnd), out var pid);
        return pid;
    }

    internal static bool TryClient(nint hwnd, out Rectangle bounds)
    {
        var window = new HWND(hwnd);
        bounds = default;
        Point origin = default;
        if (!PInvoke.GetClientRect(window, out var rect) || rect.Width < 1 || rect.Height < 1 ||
            !PInvoke.ClientToScreen(window, ref origin)) return false;
        bounds = new(origin, rect.Size);
        return true;
    }

    internal static bool TryBounds(nint hwnd, out Rectangle bounds)
    {
        var success = PInvoke.GetWindowRect(new HWND(hwnd), out var rect);
        bounds = rect;
        return success;
    }

    private static MONITORINFO Monitor(nint hwnd)
    {
        var info = new MONITORINFO { cbSize = (uint)Marshal.SizeOf<MONITORINFO>() };
        var monitor = PInvoke.MonitorFromWindow(new HWND(hwnd), MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST);
        PInvoke.GetMonitorInfo(monitor, ref info);
        return info;
    }

    internal static Rectangle Display(nint hwnd) => Monitor(hwnd).rcMonitor;
    internal static Rectangle WorkArea(nint hwnd) => Monitor(hwnd).rcWork;

    internal static bool HitGame(nint hwnd, Point point)
    {
        var game = new HWND(hwnd);
        if (PInvoke.GetForegroundWindow() != game || !TryClient(hwnd, out var client) || !client.Contains(point))
            return false;
        var hit = PInvoke.WindowFromPoint(point);
        return hit == game || PInvoke.IsChild(game, hit);
    }

    internal static void Activate(nint hwnd)
    {
        var window = new HWND(hwnd);
        if (PInvoke.IsIconic(window)) PInvoke.ShowWindowAsync(window, SHOW_WINDOW_CMD.SW_RESTORE);
        PInvoke.SetForegroundWindow(window);
    }

    internal static nint FindGame(string path, uint preferredPid = 0)
    {
        HWND best = default;
        long score = 0;
        var matches = new Dictionary<uint, bool>();
        var file = new char[Math.Max(260, path.Length + 1)];
        PInvoke.EnumWindows((window, _) =>
        {
            if (!PInvoke.IsWindowVisible(window) || !PInvoke.GetWindow(window, GET_WINDOW_CMD.GW_OWNER).IsNull)
                return true;
            var style = (WINDOW_EX_STYLE)PInvoke.GetWindowLong(window, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);
            if ((style & WINDOW_EX_STYLE.WS_EX_TOOLWINDOW) != 0) return true;

            var pid = ProcessId(window);
            if (pid == Environment.ProcessId || pid == 0) return true;
            if (!matches.TryGetValue(pid, out var matchesPath))
                matches[pid] = matchesPath = MatchesExecutable(pid, path, file);
            if (!matchesPath || !TryClient(window, out var rect) && !PInvoke.IsIconic(window)) return true;

            // Prefer the launched process, then its largest visible window over a splash screen.
            var area = Math.Max(1, (long)rect.Width * rect.Height) + (preferredPid == pid ? 1L << 40 : 0);
            if (area > score) (score, best) = (area, window);
            return true;
        }, default);
        return best;
    }

    private static bool MatchesExecutable(uint pid, string path, Span<char> file)
    {
        using var process = PInvoke.OpenProcess_SafeHandle(PROCESS_ACCESS_RIGHTS.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        var length = (uint)file.Length;
        return !process.IsInvalid && PInvoke.QueryFullProcessImageName(process, 0, file, ref length) &&
               file[..(int)length].Equals(path.AsSpan(), StringComparison.OrdinalIgnoreCase);
    }
}
