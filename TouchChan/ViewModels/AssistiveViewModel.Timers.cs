using R3;
using TouchChan.Models;

namespace TouchChan.ViewModels;

internal sealed partial class AssistiveViewModel
{
    private enum TimeoutKind { None, SingleTap, Dim, Dismiss }

    // A drag can produce hundreds of updates. Only a change of intent replaces its timers.
    public IDisposable ObserveTimers(SynchronizationContext ui, Observable<Unit> wake, Action dim)
    {
        var deadlines = State.Select(TimeoutFor).DistinctUntilChanged()
            .Merge(wake.Select(_ => TimeoutKind.Dim))
            .Select(kind => kind == TimeoutKind.None ? Observable.Empty<TimeoutKind>() :
                Observable.Timer(Delay(kind)).ObserveOn(ui).Select(_ => kind))
            .Switch();

        var repeats = State.Select(_ => Repeating).DistinctUntilChanged()
            .Select(action => action is { } repeat
                ? Observable.Interval(RepeatDelay(repeat)).ObserveOn(ui).Select(_ => repeat)
                : Observable.Empty<MenuAction>())
            .Switch();

        return Disposable.Combine(repeats.Subscribe(Repeat), deadlines.Subscribe(kind =>
        {
            if (TimeoutFor(State.Value) != kind) return;
            switch (kind)
            {
                case TimeoutKind.SingleTap: SingleTap(); break;
                case TimeoutKind.Dim: dim(); break;
                case TimeoutKind.Dismiss: Close(); break;
            }
        }));
    }

    private TimeoutKind TimeoutFor(AssistiveState state) => state.Mode switch
    {
        AssistiveMode.Idle => TimeoutKind.Dim,
        AssistiveMode.Waiting => TimeoutKind.SingleTap,
        AssistiveMode.Opening or AssistiveMode.Menu when !state.Contact => TimeoutKind.Dismiss,
        _ => TimeoutKind.None
    };

    private static TimeSpan Delay(TimeoutKind kind) => TimeSpan.FromSeconds(kind switch
    {
        TimeoutKind.Dim => AssistiveMotion.Idle,
        TimeoutKind.Dismiss => 33,
        TimeoutKind.SingleTap => .30,
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    });

    private static TimeSpan RepeatDelay(MenuAction action) =>
        TimeSpan.FromMilliseconds(action is MenuAction.VolumeUp or MenuAction.VolumeDown ? 50 : 125);
}
