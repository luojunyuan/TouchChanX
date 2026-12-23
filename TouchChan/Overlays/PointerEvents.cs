using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using R3;
using TouchChan.Models;
using TouchChan.Views;
using Windows.Win32;

namespace TouchChan.Overlays;

internal static class PointerExtensions
{
    public static PointerEvents Event(this AssistiveSurface element) => new(element);
}

/// <summary>One captured pointer per press. The move and release handlers live only for that contact.</summary>
internal sealed class PointerEvents(FrameworkElement surface)
{
    public Observable<TimeSpan> Frames => Observable.FromEvent<EventHandler, TimeSpan>(
        emit => (_, e) => emit(((RenderingEventArgs)e).RenderingTime),
        h => CompositionTarget.Rendering += h, h => CompositionTarget.Rendering -= h).DistinctUntilChanged();

    public Observable<Unit> Enter => surface.Event().Routed<MouseEventArgs>(UIElement.MouseEnterEvent)
        .Where(e => !PromotedTouch(e)).AsUnitObservable();

    public Observable<MouseEventArgs> Back => Mouse(UIElement.MouseRightButtonUpEvent);

    public Observable<PointerFrame> Drags(Func<bool> canStart)
    {
        var finger = Touch(UIElement.TouchDownEvent).Select(e => (InputDevice)e.TouchDevice);
        var mouse = Mouse(UIElement.MouseLeftButtonDownEvent).Select(e => (InputDevice)e.MouseDevice);
        return finger.Merge(mouse)
            .Where(_ => canStart() && !surface.AreAnyTouchesCaptured && !surface.IsMouseCaptured)
            .Where(device => device switch
            {
                TouchDevice touch => touch.Capture(surface),
                MouseDevice cursor => cursor.Capture(surface),
                _ => false
            })
            .Select(Track)
            .Switch();
    }

    private Observable<PointerFrame> Track(InputDevice device)
    {
        Point Position() => device is TouchDevice finger
            ? finger.GetTouchPoint(surface).Position
            : ((MouseDevice)device).GetPosition(surface);
        var start = Position();

        Observable<PointerPhase> Events(RoutedEvent touch, RoutedEvent mouse, PointerPhase phase) =>
            (device is TouchDevice
                ? Touch(touch).Where(e => e.TouchDevice == device).AsUnitObservable()
                : Mouse(mouse).AsUnitObservable())
            .Select(_ => phase);

        return Observable.Merge(
                Events(UIElement.TouchMoveEvent, UIElement.MouseMoveEvent, PointerPhase.Moved),
                Events(UIElement.TouchUpEvent, UIElement.MouseLeftButtonUpEvent, PointerPhase.Released),
                Events(UIElement.LostTouchCaptureEvent, UIElement.LostMouseCaptureEvent, PointerPhase.Canceled))
            .Prepend(PointerPhase.Pressed)
            .Select(phase => new PointerFrame(phase, start, phase == PointerPhase.Canceled ? start : Position()))
            .TakeUntil(frame => frame.IsFinal)
            .Do(onDispose: () =>
            {
                if (device is TouchDevice touch && touch.Captured == surface) touch.Capture(null);
                if (device is MouseDevice cursor && cursor.Captured == surface) cursor.Capture(null);
            });
    }

    private Observable<TouchEventArgs> Touch(RoutedEvent id) =>
        surface.Event().Routed<TouchEventArgs>(id).Do(e => e.Handled = true);

    private Observable<MouseEventArgs> Mouse(RoutedEvent id) =>
        surface.Event().Routed<MouseEventArgs>(id)
            .Do(e => e.Handled = true)
            .Where(e => !PromotedTouch(e));

    // A promoted click can arrive after the finger has already navigated to another page.
    private static bool PromotedTouch(MouseEventArgs e) =>
        e.StylusDevice?.TabletDevice.Type == TabletDeviceType.Touch ||
        ((nuint)PInvoke.GetMessageExtraInfo().Value & 0xffffff80u) == 0xff515780u;
}
