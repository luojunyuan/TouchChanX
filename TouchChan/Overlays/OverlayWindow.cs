using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;
using TouchChan.Services;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Dwm;
using Windows.Win32.UI.Shell;
using Windows.Win32.UI.WindowsAndMessaging;
using static Windows.Win32.Graphics.Dwm.DWMWINDOWATTRIBUTE;
using static Windows.Win32.UI.WindowsAndMessaging.SET_WINDOW_POS_FLAGS;
using static Windows.Win32.UI.WindowsAndMessaging.WINDOW_EX_STYLE;
using Rect = System.Drawing.Rectangle;

namespace TouchChan.Overlays;

internal enum OverlayKind { Assistive, Hud, Lock }

/// <summary>The overlays share DWM glass. Only the game lock takes keyboard focus.</summary>
internal abstract class OverlayWindow : Window
{
    private static readonly SUBCLASSPROC HudStyle = MaintainHudStyle;
    private const WINDOW_EX_STYLE HudFlags = WS_EX_LAYERED | WS_EX_TRANSPARENT;
    private const WINDOW_LONG_PTR_INDEX ExStyle = WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE;
    private readonly bool _passThrough;
    private readonly nint _owner;
    protected HWND Handle { get; private set; }
    internal bool Destroyed { get; private set; }
    private Rect _last;
    private bool _hudReady;

    protected OverlayWindow(nint owner, OverlayKind kind)
    {
        _owner = owner;
        _passThrough = kind == OverlayKind.Hud;
        ShowActivated = kind == OverlayKind.Lock;
        // WPF otherwise substitutes a hidden HWND when the lock releases its owner.
        // WS_EX_TOOLWINDOW below keeps the detached lock out of the taskbar.
        ShowInTaskbar = kind == OverlayKind.Lock;
        Topmost = _passThrough;
        ResizeMode = ResizeMode.NoResize;
        WindowStyle = WindowStyle.None;
        ThemeMode = ThemeMode.None;
        FontFamily = App.TextFont;
        Background = Brushes.Transparent;
        Focusable = ShowActivated;
        IsHitTestVisible = !_passThrough;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Width = Height = 2;
        Left = Top = -20000;
        WindowChrome.SetWindowChrome(this, new WindowChrome
        {
            CaptionHeight = 0,
            ResizeBorderThickness = new(0),
            CornerRadius = new(0),
            GlassFrameThickness = new(-1),
            UseAeroCaptionButtons = false
        });
    }

    private WINDOW_EX_STYLE ExtendedStyle => (WINDOW_EX_STYLE)PInvoke.GetWindowLong(Handle, ExStyle);

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var interop = new WindowInteropHelper(this);
        Handle = new(interop.Handle);
        if (_owner != 0) interop.Owner = _owner;
        var source = HwndSource.FromHwnd(Handle);
        source.CompositionTarget.BackgroundColor = Colors.Transparent;
        source.AddHook(Messages);

        var style = (ExtendedStyle | WS_EX_TOOLWINDOW) & ~WS_EX_APPWINDOW;
        if (!ShowActivated) style |= WS_EX_NOACTIVATE;
        if (_passThrough)
        {
            if (!PInvoke.SetWindowSubclass(Handle, HudStyle, 1, 0)) return;
            style |= HudFlags;
        }
        PInvoke.SetWindowLong(Handle, ExStyle, (int)style);
        if (_passThrough)
            _hudReady = (ExtendedStyle & HudFlags) == HudFlags &&
                PInvoke.SetLayeredWindowAttributes(Handle, default, 255, LAYERED_WINDOW_ATTRIBUTES_FLAGS.LWA_ALPHA);

        var region = PInvoke.CreateRectRgn(0, 0, -1, -1);
        var glass = new DWM_BLURBEHIND
        {
            dwFlags = PInvoke.DWM_BB_ENABLE | PInvoke.DWM_BB_BLURREGION,
            fEnable = true,
            hRgnBlur = region
        };
        PInvoke.DwmEnableBlurBehindWindow(Handle, glass);
        PInvoke.DeleteObject(region);
        SetAttribute(DWMWA_SYSTEMBACKDROP_TYPE, (int)DWM_SYSTEMBACKDROP_TYPE.DWMSBT_NONE);
        SetAttribute(DWMWA_WINDOW_CORNER_PREFERENCE, (int)DWM_WINDOW_CORNER_PREFERENCE.DWMWCP_DONOTROUND);
        SetAttribute(DWMWA_BORDER_COLOR, unchecked((int)PInvoke.DWMWA_COLOR_NONE));
    }

    private void SetAttribute(DWMWINDOWATTRIBUTE attribute, int value) =>
        PInvoke.DwmSetWindowAttribute(Handle, attribute, MemoryMarshal.AsBytes(new ReadOnlySpan<int>(in value)));

    // HwndTarget would remove WS_EX_LAYERED before HwndSource hooks run.
    private static unsafe LRESULT MaintainHudStyle(HWND hwnd, uint msg, WPARAM wp, LPARAM lp, nuint id, nuint data)
    {
        if (msg == PInvoke.WM_STYLECHANGING && (int)wp.Value == (int)ExStyle && lp.Value != 0)
        {
            ((STYLESTRUCT*)lp.Value)->styleNew |= (uint)HudFlags;
            return default;
        }
        if (msg == PInvoke.WM_NCDESTROY) PInvoke.RemoveWindowSubclass(hwnd, HudStyle, id);
        return PInvoke.DefSubclassProc(hwnd, msg, wp, lp);
    }

    private nint Messages(nint hwnd, int message, nint wp, nint lp, ref bool handled)
    {
        if (!ShowActivated && message == PInvoke.WM_MOUSEACTIVATE) { handled = true; return (int)PInvoke.MA_NOACTIVATE; }
        if (message == PInvoke.WM_NCHITTEST) { handled = true; return _passThrough ? PInvoke.HTTRANSPARENT : (int)PInvoke.HTCLIENT; }
        return 0;
    }

    internal void Place(Rect bounds)
    {
        if (Destroyed || bounds.Width <= 0 || bounds.Height <= 0) return;
        if (_passThrough)
        {
            // Never leave a fullscreen hit target when native click-through is unavailable.
            if (Handle.IsNull) new WindowInteropHelper(this).EnsureHandle();
            if (!_hudReady || (ExtendedStyle & HudFlags) != HudFlags)
            {
                if (IsVisible) Hide();
                return;
            }
        }
        if (!IsVisible)
        {
            Show();
            _last = default;
            HwndSource.FromHwnd(Handle).CompositionTarget.BackgroundColor = Colors.Transparent;
            SetAttribute(DWMWA_SYSTEMBACKDROP_TYPE, (int)DWM_SYSTEMBACKDROP_TYPE.DWMSBT_NONE);
        }
        if (bounds == _last && WindowsApi.TryBounds(Handle, out var actual) && actual == bounds) return;
        _last = bounds;
        PInvoke.SetWindowPos(Handle, default, bounds.Left, bounds.Top, bounds.Width, bounds.Height,
            SWP_NOZORDER | SWP_NOACTIVATE | SWP_NOOWNERZORDER);
        OnPlaced(bounds);
    }

    protected virtual void OnPlaced(Rect bounds) { }

    protected override void OnClosed(EventArgs e)
    {
        Destroyed = true;
        base.OnClosed(e);
    }
}
