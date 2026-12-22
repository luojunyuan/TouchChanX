using System.Windows;
using System.Windows.Media.Animation;
using R3;

namespace TouchChan.Overlays;

internal static class Motion
{
    // Keep the destination as the base value. Interruption starts at the current animated value.
    public static AnimationClock? To<T>(T target, DependencyProperty property, double to, int ms,
        double? from = null, int delay = 0, IEasingFunction? easing = null) where T : DependencyObject, IAnimatable
    {
        var start = from ?? (double)target.GetValue(property);
        target.BeginAnimation(property, null);
        target.SetValue(property, to);
        if (ms == 0 || !SystemParameters.ClientAreaAnimation) return null;

        var animation = new DoubleAnimation(start, to, TimeSpan.FromMilliseconds(ms))
        {
            EasingFunction = easing ?? new CubicEase { EasingMode = EasingMode.EaseOut },
            FillBehavior = FillBehavior.Stop
        };
        if (delay != 0)
        {
            // Hold the start value during the delay, including the four-second idle interval.
            var frames = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
            frames.KeyFrames.Add(new DiscreteDoubleKeyFrame(start, TimeSpan.Zero));
            frames.KeyFrames.Add(new DiscreteDoubleKeyFrame(start, TimeSpan.FromMilliseconds(delay)));
            frames.KeyFrames.Add(new EasingDoubleKeyFrame(to, TimeSpan.FromMilliseconds(delay + ms), animation.EasingFunction));
            return Apply(frames);
        }
        return Apply(animation);

        AnimationClock Apply(DoubleAnimationBase timeline)
        {
            var clock = timeline.CreateClock();
            target.ApplyAnimationClock(property, clock);
            return clock;
        }
    }

    public static ClockEvents Event(this Clock clock) => new(clock);

    internal readonly struct ClockEvents(Clock clock)
    {
        public Observable<Unit> Completed { get; } = Observable.FromEventHandler(
            h => clock.Completed += h, h => clock.Completed -= h).Take(1).AsUnitObservable();
    }
}
