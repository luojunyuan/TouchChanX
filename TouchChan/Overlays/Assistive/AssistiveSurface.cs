using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Media;
using R3;
using TouchChan.Models;
using TouchChan.ViewModels;
using static TouchChan.Models.AssistiveMotion;
using static TouchChan.ViewModels.AssistiveMode;

namespace TouchChan.Overlays;

/// <summary>A single retained visual. The composition clock is disconnected between animations.</summary>
internal sealed class AssistiveSurface(Action animationEnded) : FrameworkElement, IDisposable
{
    private readonly BallVisual _ball = new();
    private PanelVisual? _panel;
    private Visual? _child;
    private IDisposable? _frames;
    private AssistiveLayout _layout;
    private DotStyle _style;
    private AssistiveState _state;
    private Point _position, _from;
    private TouchMenu? _previous;
    private bool _returning;
    private double _start, _pageStart, _progress, _atClose;
    private double _idle, _idleFrom, _idleTarget, _fadeStart;
    private double _volume = -1, _meterFade = double.PositiveInfinity;
    private bool _animate;
    private double _opacity;

    internal static double Now => (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency;
    internal bool Animating => _frames != null;
    internal bool Dimmed => _idle == 1;
    internal bool CanPress => _state.AcceptsPress && (!_animate ||
        (_state.Mode != Opening || Now - _start >= Guard) && (_previous == null || Now - _pageStart >= PageGuard));

    protected override int VisualChildrenCount => _child == null ? 0 : 1;
    protected override Visual GetVisualChild(int index) =>
        index == 0 && _child != null ? _child : throw new ArgumentOutOfRangeException(nameof(index));

    // The native region limits idle input. An open menu receives taps anywhere in the client.
    protected override HitTestResult HitTestCore(PointHitTestParameters hit) =>
        new PointHitTestResult(this, hit.HitPoint);

    protected override void OnRender(DrawingContext drawingContext) =>
        drawingContext.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));

    private void Present(Visual child)
    {
        if (_child == child) return;
        if (_child != null) RemoveVisualChild(_child);
        _child = child;
        AddVisualChild(child);
    }

    public void Show(AssistiveState next, AssistiveLayout layout, AssistiveOptions options)
    {
        var last = _state;
        _state = next;
        _layout = layout;
        _style = new(options.LegacyDot);
        _opacity = options.IdleOpacity;
        if (last.Mode == Dragging && next.Mode == Dragging && _idle == 0 && _idleTarget == 0)
        {
            _position = next.Position;
            _ball.Offset = (Vector)_position;
            return;
        }
        _animate = !options.ReduceMotion && SystemParameters.ClientAreaAnimation;
        double now = Now;
        if (next.Mode != last.Mode)
        {
            _start = now;
            _from = _position;
            if (next.Mode == Closing) _atClose = _progress;
            if (next.Mode == Pressed) FadeTo(0, now);
        }

        if (next.Sheet != last.Sheet || next.IsMenu != last.IsMenu)
        {
            _previous = next.IsMenu && last.IsMenu && next.Page != last.Page ? last.Menu : null;
            _returning = _previous?.Parent == next.Page;
            _pageStart = now;
            _volume = -1;
        }
        if (next.IsMenu)
        {
            _idle = _idleTarget = 0;
            var item = next.Highlight < 0 ? null : next.Menu.Items[next.Highlight];
            AutomationProperties.SetName(this, item == null ? Strings.DisplayName : item.IsBack ? Strings.MenuBack : item.Label);
        }
        else if (last.Mode != next.Mode || _child == null)
            AutomationProperties.SetName(this, Strings.DisplayName);

        DrawFrame(now);
    }

    public void DimBall(bool dim)
    {
        if (_state.Mode != AssistiveMode.Idle) return;
        FadeTo(dim ? 1 : 0, Now);
        DrawFrame(Now);
    }

    private void FadeTo(double target, double now)
    {
        _idleFrom = _idle;
        _idleTarget = target;
        _fadeStart = now;
    }

    public void SetBackdrop(Brush? backdrop)
    {
        if (backdrop != null && _state.IsMenu) (_panel ??= new()).SetBackdrop(backdrop);
        else _panel?.SetBackdrop(null);
    }

    public void ShowVolume(double level)
    {
        if (!_state.IsMenu) return;
        _volume = level;
        _meterFade = double.PositiveInfinity;
        DrawFrame(Now);
    }

    public void FadeMeter()
    {
        if (_volume < 0) return;
        _meterFade = Now;
        DrawFrame(Now);
    }

    private void DrawFrame(double now)
    {
        bool moving = _state.IsMenu || _state.Mode == Closing ? DrawMenu(now) : DrawBall(now);
        if (moving)
        {
            _frames ??= this.Event().Frames.Subscribe(_ => DrawFrame(Now));
            return;
        }

        DisposeFrames();
        if (_state.Mode is Docking or Opening or Closing) animationEnded();
    }

    private bool DrawBall(double now)
    {
        bool snapping = _state.Mode == Docking && _animate && now - _start < Dock;
        _position = snapping ? Between(_from, _state.Position, Ease((now - _start) / Dock)) : _state.Position;
        if (_idle != _idleTarget)
        {
            double t = (now - _fadeStart) / (_idleTarget == 0 ? Reveal : Dim);
            _idle = t >= 1 || !_animate ? _idleTarget : _idleFrom + (_idleTarget - _idleFrom) * Ease(t);
        }
        _ball.Update(BallBounds(), _style, _idle, _opacity);
        Present(_ball);
        return snapping || _idle != _idleTarget;
    }

    private Rect BallBounds() => new(_position, new Size(_layout.Dot, _layout.Dot));

    private bool DrawMenu(double now)
    {
        _position = _state.Position;
        double elapsed = _animate ? now - _start : 1;
        bool closing = _state.Mode == Closing;
        _progress = _state.Mode switch
        {
            Opening => Classic(elapsed),
            Closing => _atClose * (1 - Ease(elapsed / AssistiveMotion.Close)),
            _ => 1
        };

        double pageTime = now - _pageStart;
        if (!_animate || pageTime >= Page) _previous = null;
        double meter = 1;
        if (_volume >= 0 && now >= _meterFade)
        {
            meter = _animate ? 1 - Ease((now - _meterFade) / .5) : 0;
            if (meter == 0) _volume = -1;
        }

        if (_progress > 0)
        {
            _panel ??= new();
            _panel.Update(new(BallBounds(), _layout.MenuFrame(_position), _style, _state.Menu, _progress,
                _state.Highlight, _previous, pageTime, _returning, _volume, meter, closing));
            Present(_panel);
        }
        else
        {
            _ball.Update(BallBounds(), _style, 0);
            Present(_ball);
        }
        return (closing ? _progress > 0 : _progress < 1) || _previous != null ||
            (_volume >= 0 && now >= _meterFade);
    }

    private void DisposeFrames()
    {
        _frames?.Dispose();
        _frames = null;
    }

    public void Dispose() => DisposeFrames();
}
