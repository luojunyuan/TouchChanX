using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using R3;
using TouchChan.Input;

namespace TouchChan.Overlays;

internal sealed partial class GestureToast : Border
{
    private readonly DispatcherSynchronizationContext _ui;
    public bool Active { get; private set; }

    public GestureToast()
    {
        InitializeComponent();
        _ui = new(Dispatcher);
    }

    // Switch cancels the old timeout, even if a new gesture arrives during the exit animation.
    public Observable<Unit> Listen(Observable<TouchAction> gestures) =>
        gestures.Select(Show).Switch().Do(_ => Active = false);

    private Observable<Unit> Show(TouchAction action)
    {
        (Icon.Text, Message.Text) = action switch
        {
            TouchAction.RightClick => ("\uE962", Strings.RightClick),
            TouchAction.Space => ("\uE765", Strings.SpaceKey),
            TouchAction.ScrollUp => ("\uE74A", Strings.ScrollUp),
            TouchAction.ScrollDown => ("\uE74B", Strings.ScrollDown),
            _ => throw new ArgumentOutOfRangeException(nameof(action))
        };

        Active = true;
        Motion.To(Offset, TranslateTransform.YProperty, 0, 280, easing: new QuinticEase { EasingMode = EasingMode.EaseOut });
        Motion.To(this, OpacityProperty, 1, 180);
        return Observable.Timer(TimeSpan.FromSeconds(1.6)).ObserveOn(_ui).Select(_ => HideToast()).Switch();
    }

    private Observable<Unit> HideToast()
    {
        var ease = new QuinticEase { EasingMode = EasingMode.EaseIn };
        Motion.To(this, OpacityProperty, 0, 220, easing: ease);
        var clock = Motion.To(Offset, TranslateTransform.YProperty, -126, 220, easing: ease);
        return clock?.Event().Completed ?? Observable.Return(Unit.Default);
    }
}
