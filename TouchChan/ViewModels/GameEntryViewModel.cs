using R3;
using TouchChan.Models;

namespace TouchChan.ViewModels;

public sealed class GameEntryViewModel(GameEntry game)
{
    public string Path => game.Path;
    public BindableReactiveProperty<string> Name { get; } = new(game.Name);
    public BindableReactiveProperty<bool> External { get; } = new(game.External);
    public BindableReactiveProperty<bool> HighDpi { get; } = new(game.HighDpi);
    internal ReactiveProperty<DateTimeOffset?> LastPlayedAt { get; } = new(game.LastPlayedAt);

    internal Observable<Unit> Changes => Observable.Merge(
        Name.Skip(1).AsUnitObservable(), External.Skip(1).AsUnitObservable(),
        HighDpi.Skip(1).AsUnitObservable(), LastPlayedAt.Skip(1).AsUnitObservable());

    public GameEntry Snapshot() => game with
    {
        Name = Name.Value,
        External = External.Value,
        HighDpi = HighDpi.Value,
        LastPlayedAt = LastPlayedAt.Value
    };
}
