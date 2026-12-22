using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;
using static TouchChan.Tests.Program;
using static Windows.Win32.PInvoke;
using static Windows.Win32.UI.WindowsAndMessaging.SET_WINDOW_POS_FLAGS;
using Point = System.Drawing.Point;
using Rect = System.Drawing.Rectangle;

namespace TouchChan.Tests;

internal sealed partial class DesktopTests(App app, string signal, string output, string fileName)
{
    private static IEnumerable<T> Find<T>(DependencyObject root)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); ++i)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T view) yield return view;
            foreach (var item in Find<T>(child)) yield return item;
        }
    }

    private void Shot(FrameworkElement view, string name, FrameworkElement? crop = null)
    {
        view.UpdateLayout();
        var image = new RenderTargetBitmap((int)view.ActualWidth, (int)view.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        image.Render(view);
        var png = new PngBitmapEncoder();
        BitmapSource result = image;
        if (crop != null)
        {
            var p = crop.TranslatePoint(new(), view);
            result = new CroppedBitmap(image, new Int32Rect((int)p.X, (int)p.Y, (int)crop.ActualWidth, (int)crop.ActualHeight));
        }
        png.Frames.Add(BitmapFrame.Create(result));
        using var file = File.Create(Path.Combine(output, name + ".png"));
        png.Save(file);
    }

    private static string WindowText(nint hwnd)
    {
        Span<char> text = stackalloc char[128];
        return text[..GetWindowText(new HWND(hwnd), text)].ToString();
    }

    private static int ExtendedStyle(nint hwnd) => GetWindowLong(new HWND(hwnd), WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);
    private static nint OwnerOf(nint hwnd) => GetWindow(new HWND(hwnd), GET_WINDOW_CMD.GW_OWNER);

    private static nint FindSplash()
    {
        nint result = 0;
        EnumWindows((hwnd, _) =>
        {
            var pid = ProcessId(hwnd);
            if (pid != Environment.ProcessId || !IsWindowVisible(hwnd)) return true;
            if (WindowText(hwnd) != Strings.Starting) return true;
            result = hwnd;
            return false;
        }, 0);
        return result;
    }

    private static void CheckSplash(nint library)
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 14393)) throw new PlatformNotSupportedException();
        var splash = FindSplash();
        Check(splash != 0 && GetForegroundWindow() != splash && (ExtendedStyle(splash) & 0x80800A8) == 0x80800A8,
            "splash is visible, topmost and does not activate");
        var work = WorkArea(library);
        var x = work.Left + work.Width / 2;
        var y = work.Top + work.Height / 2;
        Check(TryBounds(splash, out var r) && r.Width == GetDpiForWindow(new HWND(library)) && r.Height == r.Width &&
              Math.Abs(r.Left + r.Width / 2 - x) <= 1 && Math.Abs(r.Top + r.Height / 2 - y) <= 1 &&
              WindowFromPoint(new Point(x, y)) != splash, "DPI-scaled centered click-through splash");
    }

    private static Rect Region(nint hwnd)
    {
        using var region = CreateRectRgn_SafeHandle(0, 0, 0, 0);
        GetWindowRgn(new HWND(hwnd), region);
        GetRgnBox(region, out var rect);
        return rect;
    }

    private static Rect CheckDotShape(AssistiveWindow overlay, bool circular)
    {
        using var region = CreateRectRgn_SafeHandle(0, 0, 0, 0);
        GetWindowRgn(new HWND(new WindowInteropHelper(overlay).Handle), region);
        GetRgnBox(region, out var box);
        Rect r = box;
        var corner = r.Width / 10;
        Check(r.Width > 0 && r.Width == r.Height && PtInRegion(region, r.Left + r.Width / 2, r.Top + r.Height / 2)
              && (bool)PtInRegion(region, r.Left + corner, r.Top + corner) != circular,
            circular ? "round hit region excludes corners" : "rounded square restores corner hits");
        return r;
    }

    private static void RaiseFixture(nint hwnd)
    {
        // A test launched by a background terminal may be shown underneath the foreground application.
        const SET_WINDOW_POS_FLAGS keepBoundsAndFocus = SWP_NOSIZE | SWP_NOMOVE | SWP_NOACTIVATE;
        SetWindowPos(new HWND(hwnd), HWND.HWND_TOPMOST, 0, 0, 0, 0, keepBoundsAndFocus);
        SetWindowPos(new HWND(hwnd), HWND.HWND_NOTOPMOST, 0, 0, 0, 0, keepBoundsAndFocus);
    }

    private async Task WaitForDots(int expected)
    {
        for (int i = 0; i < 50 && app.Windows.OfType<AssistiveWindow>().Count() != expected; ++i)
            await Task.Delay(100);
        Check(app.Windows.OfType<AssistiveWindow>().Count() == expected, $"remaining game overlays = {expected}");
    }
}
