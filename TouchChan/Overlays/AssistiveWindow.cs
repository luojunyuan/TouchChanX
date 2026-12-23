using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using R3;
using TouchChan.Models;
using TouchChan.ViewModels;
using TouchChan.Views;
using Windows.Win32;
using Windows.Win32.Graphics.Gdi;
using Rect = System.Drawing.Rectangle;

namespace TouchChan.Overlays;

/// <summary>Owns the game-relative HWND and its hit region. All view coordinates are client-relative.</summary>
internal sealed class AssistiveWindow : OverlayWindow
{
    private readonly AssistiveSurface _surface;
    private readonly AssistiveViewModel _model;
    private readonly IDisposable _subscriptions;
    private readonly Subject<double> _volume = new();
    private bool _clipped;

    internal bool BlocksGame => _model.State.Value.Mode != AssistiveMode.Idle;
    internal bool Animating => _surface.Animating;

    public AssistiveWindow(nint owner, DockPosition dock, AssistiveOptions options, Action<DockPosition> saveDock,
        Action<MenuAction> execute, Action customize) : base(owner, OverlayKind.Assistive)
    {
        Title = Strings.DisplayName;
        _model = new(dock, saveDock, execute, options);
        Content = _surface = new(_model.AnimationEnded);
        System.Windows.Input.Stylus.SetIsPressAndHoldEnabled(_surface, false);
        System.Windows.Input.Stylus.SetIsFlicksEnabled(_surface, false);
        var input = _surface.Event();
        var ui = new DispatcherSynchronizationContext(Dispatcher);
        var states = _model.State;
        var wake = input.Enter.Where(_ => states.Value.Mode == AssistiveMode.Idle)
            .Do(_ => _surface.DimBall(false));
        _subscriptions = Disposable.Combine(
            this.Event().VisibilityChanged.Where(visible => !visible).Subscribe(_ => CancelInput()),
            input.Drags(() => _surface.CanPress).Subscribe(HandlePointer),
            input.Back.Where(_ => _surface.CanPress).Subscribe(_ =>
            {
                if (_model.State.Value.IsMenu) _model.Back();
                else
                {
                    CancelInput();
                    customize();
                }
            }),
            _model.ObserveTimers(ui, wake, () => _surface.DimBall(true)),
            _volume.Do(_surface.ShowVolume).Debounce(TimeSpan.FromSeconds(1.5)).ObserveOn(ui)
                .Subscribe(_ => _surface.FadeMeter()),
            states.Select(BackdropRegion).DistinctUntilChanged()
                .Select(region => region.IsEmpty ? Observable.Return<ImageBrush?>(null) :
                    Observable.FromAsync<ImageBrush?>(async token =>
                        await Task.Run(() => MenuBackdrop.Sample(owner, region), token)).ObserveOn(ui))
                .Switch().Subscribe(_surface.SetBackdrop),
            states.Skip(1).Subscribe(Render));
    }

    private Rect BackdropRegion(AssistiveState state)
    {
        if (!state.IsMenu && state.Mode != AssistiveMode.Closing) return default;
        var dpi = VisualTreeHelper.GetDpi(this);
        var frame = _model.Frame;
        return new((int)(frame.X * dpi.DpiScaleX), (int)(frame.Y * dpi.DpiScaleY),
            (int)(frame.Width * dpi.DpiScaleX), (int)(frame.Height * dpi.DpiScaleY));
    }

    internal Point MenuCenter(MenuTarget target) => _model.State.Value.Menu.Center(target, _model.Frame);
    internal void VolumeChanged(double volume) => _volume.OnNext(volume);

    private void HandlePointer(PointerFrame frame)
    {
        _model.Handle(frame, AssistiveSurface.Now);
        if (!frame.IsFinal && !_model.State.Value.Contact) ReleasePointer();
    }

    private void ReleasePointer()
    {
        _surface.ReleaseAllTouchCaptures();
        _surface.ReleaseMouseCapture();
    }

    private void CancelInput()
    {
        _model.Cancel();
        ReleasePointer();
    }

    protected override void OnPlaced(Rect bounds)
    {
        var dpi = VisualTreeHelper.GetDpi(this);
        var layout = new AssistiveLayout(bounds.Width / dpi.DpiScaleX, bounds.Height / dpi.DpiScaleY);
        if (_model.Layout == layout)
        {
            if (_clipped) SetRegion(DotRegion(_model.State.Value.Position));
            return;
        }
        CancelInput();
        _model.Resize(layout);
    }

    internal void SetAssistive(AssistiveOptions options)
    {
        if (Destroyed || _model.Options == options) return;
        _model.Configure(options);
        ReleasePointer();
    }

    private void Render(AssistiveState state)
    {
        if (Destroyed || Handle.IsNull) return;
        if (state.IsDot && (!_clipped || state.Mode == AssistiveMode.Idle)) SetRegion(DotRegion(state.Position));
        else if (_clipped && !state.IsDot) SetRegion(default);
        _surface.Show(state, _model.Layout, _model.Options);
    }

    private HRGN DotRegion(Point p)
    {
        var dpi = VisualTreeHelper.GetDpi(this);
        int x = (int)Math.Round(p.X * dpi.DpiScaleX);
        int y = (int)Math.Round(p.Y * dpi.DpiScaleY);
        int size = (int)Math.Ceiling(_model.Layout.Dot * dpi.DpiScaleX);
        // Both GDI constructors exclude the bottom and right outline pixels.
        int right = x + size + 1, bottom = y + size + 1;
        if (!_model.Options.LegacyDot) return PInvoke.CreateEllipticRgn(x, y, right, bottom);
        var diameter = Math.Max(1, (int)Math.Round(size * 26d / 60));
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
        _model.Dispose();
        _surface.Dispose();
        _volume.Dispose();
        base.OnClosed(e);
    }
}
