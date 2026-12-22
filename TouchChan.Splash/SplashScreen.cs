using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.HiDpi;
using Windows.Win32.UI.WindowsAndMessaging;

namespace TouchChan.Splash;

public interface ISplashScreen : IDisposable
{
    void Show();
}

public static class SplashScreen
{
    public static ISplashScreen Create(Stream resource, SynchronizationContext? ctx = null,
        nint referenceWindow = 0, string title = "Splash Screen")
        => ctx is null
            ? new ThreadSplashScreen(resource) { ReferenceWindow = referenceWindow, Title = title }
            : new SyncContextSplashScreen(resource, ctx) { ReferenceWindow = referenceWindow, Title = title };
}

public sealed class ThreadSplashScreen(Stream resource) : SplashScreenBase(resource), ISplashScreen
{
    private readonly ManualResetEvent _disposeEvent = new(false);
    private Thread? _thread;
    private bool _disposed;

    public void Show()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_thread != null) return;
        _thread = new Thread(Run) { IsBackground = true, Name = "TouchChan.Splash" };
        _thread.Start();
    }

    private void Run()
    {
        try
        {
            DisplaySplash();
            _disposeEvent.WaitOne();
        }
        catch (Exception ex) when (ex is ExternalException or ArgumentException or InvalidOperationException)
        {
            Debug.WriteLine(ex);
        }
        finally { ReleaseResources(); }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _disposeEvent.Set();
        if (_thread == null) ReleaseResources();
        else _thread.Join();
        _disposeEvent.Dispose();
    }
}

public sealed class SyncContextSplashScreen(Stream resource, SynchronizationContext synchronization) : SplashScreenBase(resource), ISplashScreen
{
    public void Show() => synchronization.Send(_ => DisplaySplash(), null);

    public void Dispose() => synchronization.Send(_ => ReleaseResources(), null);
}

public abstract class SplashScreenBase(Stream resource)
{
    private const string ClassName = "TouchChan.Splash";
    private readonly Bitmap _image = LoadBitmap(resource);
    private HWND _hWndSplash;
    internal nint ReferenceWindow { get; init; }
    internal string Title { get; init; } = "Splash Screen";

    private static Bitmap LoadBitmap(Stream s)
    {
        using var img = Image.FromStream(s);
        return new Bitmap(img);
    }

    static unsafe SplashScreenBase()
    {
        fixed (char* lpClassName = ClassName)
        {
            var wndClass = new WNDCLASSEXW
            {
                cbSize = (uint)Marshal.SizeOf<WNDCLASSEXW>(),
                lpfnWndProc = &WndProc,
                lpszClassName = new(lpClassName),
                hInstance = default,
            };
            PInvoke.RegisterClassEx(in wndClass);
        }
    }

    protected unsafe void DisplaySplash()
    {
        if (!_hWndSplash.IsNull) return;
        var image = _image;
        var monitor = PInvoke.MonitorFromWindow(new HWND(ReferenceWindow), MONITOR_FROM_FLAGS.MONITOR_DEFAULTTOPRIMARY);
        double scale = GetDpiScale(monitor);

        const int baseLogicalWidth = 96;
        const int baseLogicalHeight = 96;

        int width = (int)Math.Round(baseLogicalWidth * scale);
        int height = (int)Math.Round(baseLogicalHeight * scale);

        var (x, y) = CenterToScreen(monitor, width, height);

        _hWndSplash = PInvoke.CreateWindowEx(
            WINDOW_EX_STYLE.WS_EX_TOOLWINDOW |
            WINDOW_EX_STYLE.WS_EX_TRANSPARENT |
            WINDOW_EX_STYLE.WS_EX_TOPMOST |
            WINDOW_EX_STYLE.WS_EX_NOACTIVATE |
            WINDOW_EX_STYLE.WS_EX_LAYERED,
            ClassName,
            Title,
            WINDOW_STYLE.WS_POPUP,
            x, y, width, height,
            HWND.Null, null, null, null);

        if (_hWndSplash.IsNull) throw new Win32Exception();
        using var sizedBitmap = new Bitmap(width, height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(sizedBitmap))
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.HighQuality;
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;

            g.Clear(Color.Transparent);
            g.DrawImage(image, new Rectangle(0, 0, width, height));
        }

        var screenDc = PInvoke.GetDC(HWND.Null);
        var memDc = PInvoke.CreateCompatibleDC(screenDc);
        HGDIOBJ hBitmap = default, oldBitmap = default;
        try
        {
            if (memDc.IsNull) throw new Win32Exception();
            hBitmap = (HGDIOBJ)sizedBitmap.GetHbitmap(Color.FromArgb(0));
            oldBitmap = PInvoke.SelectObject(memDc, hBitmap);
            if (oldBitmap.IsNull) throw new Win32Exception();

            var blend = new BLENDFUNCTION
            {
                BlendOp = (byte)PInvoke.AC_SRC_OVER,
                SourceConstantAlpha = 255,
                AlphaFormat = (byte)PInvoke.AC_SRC_ALPHA
            };

            var ptSrc = Point.Empty;
            var ptDest = new Point(x, y);
            var size = new SIZE { cx = width, cy = height };
            if (!PInvoke.UpdateLayeredWindow(_hWndSplash, screenDc, &ptDest, &size, memDc, &ptSrc,
                default, &blend, UPDATE_LAYERED_WINDOW_FLAGS.ULW_ALPHA))
                throw new Win32Exception();

            // WS_VISIBLE at creation can take foreground focus even with WS_EX_NOACTIVATE.
            PInvoke.ShowWindow(_hWndSplash, SHOW_WINDOW_CMD.SW_SHOWNOACTIVATE);
        }
        finally
        {
            if (!oldBitmap.IsNull) PInvoke.SelectObject(memDc, oldBitmap);
            if (!hBitmap.IsNull) PInvoke.DeleteObject(hBitmap);
            if (!memDc.IsNull) PInvoke.DeleteDC(memDc);
            PInvoke.ReleaseDC(HWND.Null, screenDc);
        }
    }

    protected void ReleaseResources()
    {
        _image.Dispose();
        if (!_hWndSplash.IsNull) PInvoke.DestroyWindow(_hWndSplash);
        _hWndSplash = default;
    }

    private static (int X, int Y) CenterToScreen(HMONITOR monitor, int width, int height)
    {
        var info = new MONITORINFO { cbSize = (uint)Marshal.SizeOf<MONITORINFO>() };
        PInvoke.GetMonitorInfo(monitor, ref info);
        var work = info.rcWork;
        return (work.left + (work.Width - width) / 2, work.top + (work.Height - height) / 2);
    }

    private static double GetDpiScale(HMONITOR monitor)
    {
        if (monitor != nint.Zero && OperatingSystem.IsWindowsVersionAtLeast(8, 1))
        {
            PInvoke.GetDpiForMonitor(monitor, MONITOR_DPI_TYPE.MDT_EFFECTIVE_DPI, out var dpi, out _);

            return dpi == 0 ? 1 : dpi / 96d;
        }

        return 1.0;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static LRESULT WndProc(HWND hwnd, uint uMsg, WPARAM wParam, LPARAM lParam)
        => PInvoke.DefWindowProc(hwnd, uMsg, wParam, lParam);
}
