using System.Windows;
using System.Windows.Media;
using R3;
using TouchChan.Models;
using TouchChan.ViewModels;
using Windows.Win32;
using Windows.Win32.Graphics.Gdi;
using Rect = System.Drawing.Rectangle;

namespace TouchChan.Overlays;

/// <summary>Owns the game-relative HWND and its hit region. All view coordinates are client-relative.</summary>
internal sealed class AssistiveWindow : OverlayWindow
{
    private readonly AssistiveSurface _surface = new();
    private readonly AssistiveViewModel _model;
    private readonly IDisposable _subscriptions;
    private bool _legacyDot;
    private bool _clipped;

    internal bool BlocksGame => _model.State.Value.Mode != AssistiveMode.Idle;

    public AssistiveWindow(nint owner, DockPosition dock, bool legacyDot, Action<DockPosition> saveDock,
        Action<MenuAction> execute) : base(owner, OverlayKind.Assistive)
    {
        Title = Strings.DisplayName;
        _legacyDot = legacyDot;
        _model = new(dock, saveDock, execute);
        Content = _surface;
        _subscriptions = Disposable.Combine(
            _surface.Event().Drags(() => _model.State.Value.AcceptsPress).Subscribe(HandlePointer),
            _model.State.Skip(1).Select(Render).Switch().Subscribe(_ => _model.AnimationEnded()));
    }

    private void HandlePointer(PointerFrame frame)
    {
        var hit = _model.State.Value.Mode is AssistiveMode.Menu
            ? _surface.Track(frame) : default;
        _model.Handle(frame, hit.Inside, hit.Target);
    }

    protected override void OnPlaced(Rect bounds)
    {
        var dpi = VisualTreeHelper.GetDpi(this);
        var layout = new AssistiveLayout(bounds.Width / dpi.DpiScaleX, bounds.Height / dpi.DpiScaleY);
        if (_model.Layout == layout)
        {
            // The same DIP size can span a different number of pixels after a monitor change.
            if (_clipped) SetRegion(DotRegion(_model.State.Value.Position));
            return;
        }
        _surface.ReleaseAllTouchCaptures();
        _surface.ReleaseMouseCapture();
        _model.Resize(layout);
    }

    internal void SetLegacyDot(bool value)
    {
        if (Destroyed || _legacyDot == value) return;
        _legacyDot = value;
        if (!Handle.IsNull && _model.State.Value.Mode is AssistiveMode.Idle)
            _model.State.ForceNotify();
    }

    private Observable<Unit> Render(AssistiveState state)
    {
        if (Destroyed) return Observable.Empty<Unit>();
        if (state.Mode == AssistiveMode.Idle) SetRegion(DotRegion(state.Position));
        else if (_clipped && !state.IsDot) SetRegion(default);
        return _surface.Show(state, _model.Layout, _legacyDot);
    }

    private HRGN DotRegion(Point p)
    {
        var dpi = VisualTreeHelper.GetDpi(this);
        int x = (int)Math.Round(p.X * dpi.DpiScaleX);
        int y = (int)Math.Round(p.Y * dpi.DpiScaleY);
        int size = (int)Math.Ceiling(_model.Layout.Dot * dpi.DpiScaleX);
        // Both GDI constructors exclude the bottom and right outline pixels.
        int right = x + size + 1, bottom = y + size + 1;
        if (!_legacyDot) return PInvoke.CreateEllipticRgn(x, y, right, bottom);
        var diameter = Math.Max(1, (int)Math.Round(size * 2 * AssistiveLayout.CornerRatio(true)));
        return PInvoke.CreateRoundRectRgn(x, y, right, bottom, diameter, diameter);
    }

    private void SetRegion(HRGN region)
    {
        // Only a successful SetWindowRgn transfers ownership to the system.
        if (PInvoke.SetWindowRgn(Handle, region, true) != 0) _clipped = !region.IsNull;
        else if (!region.IsNull) PInvoke.DeleteObject(region);
    }

    protected override void OnClosed(EventArgs e)
    {
        _subscriptions.Dispose();
        _model.State.Dispose();
        base.OnClosed(e);
    }
}
