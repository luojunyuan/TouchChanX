using System.Collections.ObjectModel;
using System.IO;
using R3;
using TouchChan.Models;

namespace TouchChan.ViewModels;

public sealed class HomePageViewModel
{
    private readonly ObservableCollection<GameEntryViewModel> _games = [];
    private readonly IUserDialogs _dialogs;
    private readonly Subject<Unit> _membershipChanged = new();

    public ReadOnlyObservableCollection<GameEntryViewModel> GameItems { get; }
    public BindableReactiveProperty<GameEntryViewModel?> SelectedGame { get; } = new(null);

    public BindableReactiveProperty<bool> Busy { get; } = new(false);
    internal BindableReactiveProperty<GameActivity> Activity { get; } = new(GameActivity.Stopped);
    public BindableReactiveProperty<bool> Running { get; }
    public BindableReactiveProperty<string> LaunchLabel { get; }
    public BindableReactiveProperty<string> GameSummary { get; }
    public BindableReactiveProperty<bool> Tap { get; }
    public BindableReactiveProperty<bool> Gestures { get; }
    public BindableReactiveProperty<bool> Battery { get; }
    public BindableReactiveProperty<string> ToolCount { get; }
    internal ReadOnlyReactiveProperty<ToolOptions> Tools { get; }
    internal Observable<Unit> Changes { get; }
    public BindableReactiveProperty<string> LauncherName { get; }
    public ReactiveCommand ConfigureCommand { get; } = new();
    public ReactiveCommand SettingsCommand { get; } = new();
    public ReactiveCommand LaunchSelectedGameCommand { get; } = new();

    internal HomePageViewModel(AppSettings settings, IUserDialogs dialogs, Observable<LauncherSettings> launcher)
    {
        _dialogs = dialogs;
        LauncherName = launcher.Select(value => Path.GetFileName(value.Path)).ToBindableReactiveProperty("");
        Running = Activity.Select(state => state != GameActivity.Stopped).ToBindableReactiveProperty(false);
        GameSummary = SelectedGame.Select(game => game == null ? Observable.Return("") :
                Observable.CombineLatest(game.LastPlayedAt, game.External, LauncherName, Running, FormatSummary))
            .Switch().ToBindableReactiveProperty("");
        LaunchLabel = Observable.CombineLatest(Activity, Busy, static (state, busy) => state switch
        {
            GameActivity.Attached => Strings.ReturnGame,
            GameActivity.Detected => Strings.AttachGame,
            _ => busy ? Strings.Starting : Strings.HomeLaunch
        }).ToBindableReactiveProperty(Strings.HomeLaunch);
        var tools = settings.Tools ?? new();
        Tap = new(tools.Tap);
        Gestures = new(tools.Gestures);
        Battery = new(tools.Battery);
        Tools = Observable.CombineLatest(Tap, Gestures, Battery, static (tap, gestures, battery) =>
            new ToolOptions(tap, gestures, battery)).ToReadOnlyReactiveProperty(tools);
        ToolCount = Tools.Select(t => ((t.Tap ? 1 : 0) + (t.Gestures ? 1 : 0) + (t.Battery ? 1 : 0)).ToString())
            .ToBindableReactiveProperty("0");
        GameItems = new(_games);
        foreach (var game in settings.Games ?? [])
            if (game is not null)
                AddGame(settings.ExternalLauncherEnabled ? game with { External = true } : game);
        SelectedGame.Value = _games.FirstOrDefault(g => StringComparer.OrdinalIgnoreCase.Equals(g.Path, settings.SelectedPath))
            ?? _games.FirstOrDefault();

        // Switch releases subscriptions to removed games, including their launcher and DPI options.
        var itemChanges = _membershipChanged.Prepend(Unit.Default)
            .Select(_ => Observable.Merge(_games.Select(game => game.Changes))).Switch();
        Changes = Observable.Merge(_membershipChanged, itemChanges, SelectedGame.Skip(1).AsUnitObservable(),
            Tools.Skip(1).AsUnitObservable());
    }

    private static string FormatSummary(DateTimeOffset? played, bool external, string launcher, bool running)
    {
        if (running) return Strings.Running;
        var date = played is { } time ? string.Format(Strings.LastPlayed, time.ToLocalTime()) : Strings.NeverPlayed;
        return external && launcher.Length > 0 ? $"{date} · {launcher}" : date;
    }

    internal GameEntryViewModel? FindGame(string path) =>
        _games.FirstOrDefault(item => StringComparer.OrdinalIgnoreCase.Equals(item.Path, path));

    internal void RecordPlay(string path, DateTimeOffset started)
    {
        FindGame(path)?.LastPlayedAt.Value = started;
    }

    public ReactiveCommand DirectCommand => field ??= new(_ =>
    {
        if (SelectedGame.Value is { } game) game.External.Value = false;
    });

    public ReactiveCommand ExternalCommand => field ??= new(_ =>
    {
        if (SelectedGame.Value is { } game && LauncherName.Value != "") game.External.Value = true;
    });

    public ReactiveCommand AddGameCommand => field ??= new(_ =>
    {
        Apply(new AddGames(_dialogs.PickGames()));
    });

    public ReactiveCommand<string[]> AddBunchGamesCommand => field ??= new(paths => Apply(new AddGames(paths)));

    public ReactiveCommand RenameSelectedGameCommand => field ??= new(async (_, _) =>
    {
        if (SelectedGame.Value is not { } game)
            return;

        var name = await _dialogs.RenameGameAsync(game.Name.Value);
        if (!string.IsNullOrWhiteSpace(name))
            Apply(new RenameGame(game, name.Trim()));
    }, awaitOperation: AwaitOperation.Drop);

    public ReactiveCommand RemoveSelectedGameCommand => field ??= new(_ =>
    {
        if (SelectedGame.Value is { } game)
            Apply(new RemoveGame(game));
    });

    private sealed record AddGames(string[] Paths);
    private sealed record RenameGame(GameEntryViewModel Game, string Name);
    private sealed record RemoveGame(GameEntryViewModel Game);
    private readonly union GameEdit(AddGames, RenameGame, RemoveGame);

    private void Apply(GameEdit edit)
    {
        switch (edit)
        {
            case AddGames(var paths):
                var count = _games.Count;
                foreach (var path in paths)
                    if (GamePath.Resolve(path) is { } added) AddGame(added);
                if (_games.Count == count)
                    return;
                SelectedGame.Value = _games[count];
                break;
            case RenameGame(var game, var name):
                game.Name.Value = name;
                return;
            case RemoveGame(var removed):
                _games.Remove(removed);
                SelectedGame.Value = _games.FirstOrDefault();
                break;
        }

        _membershipChanged.OnNext(Unit.Default);
    }

    private void AddGame(GameEntry game)
    {
        if (string.IsNullOrWhiteSpace(game.Path) || FindGame(game.Path) != null) return;
        if (string.IsNullOrWhiteSpace(game.Name)) game = game with { Name = Path.GetFileNameWithoutExtension(game.Path) };
        _games.Add(new(game));
    }
}
