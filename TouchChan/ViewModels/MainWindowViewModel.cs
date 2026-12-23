using R3;
using TouchChan.Models;

namespace TouchChan.ViewModels;

public sealed class MainWindowViewModel : IDisposable
{
    private readonly IUserDialogs _dialogs;
    private readonly Func<LaunchRequest, Task> _launch;
    private readonly ReactiveProperty<LauncherSettings> _launcher;
    private readonly IDisposable _subscriptions;

    public HomePageViewModel Home { get; }
    public BindableReactiveProperty<object> Current { get; }
    public BindableReactiveProperty<bool> CanGoBack { get; }
    public BindableReactiveProperty<string> BackLabel { get; }
    public AssistiveSettingsViewModel Dot { get; }
    internal ReactiveProperty<DockPosition> Dock { get; }
    internal Observable<Unit> Changes { get; }
    internal Observable<string?> ActivityPath { get; }

    internal MainWindowViewModel(AppSettings state, IUserDialogs dialogs, Func<LaunchRequest, Task> launch)
    {
        _dialogs = dialogs;
        _launch = launch;
        _launcher = new(LauncherSettings.From(state));
        Dock = new(state.Dock ?? new());
        Dot = new(state);
        Home = new(state, dialogs, _launcher);
        Current = new(Home);
        CanGoBack = Current.Select(page => page is SettingsPageViewModel).ToBindableReactiveProperty(false);
        BackLabel = Current.Select(page => page is SettingsPageViewModel settings
                ? settings.IsAboutOpen.Select(open => open ? Strings.BackToSettings : Strings.Back)
                : Observable.Return(Strings.Back))
            .Switch().ToBindableReactiveProperty(Strings.Back);

        Changes = Observable.Merge(Home.Changes, _launcher.Skip(1).AsUnitObservable(),
            Dot.Options.Skip(1).AsUnitObservable(), Dock.Skip(1).AsUnitObservable());
        ActivityPath = Observable.CombineLatest(Current, Home.SelectedGame, Home.Busy,
            (page, game, busy) => page == Home && !busy ? game?.Path : null).DistinctUntilChanged();

        _subscriptions = Disposable.Combine(Dot,
            Home.SettingsCommand.Subscribe(_ => Configure(null)),
            Home.ConfigureCommand.Subscribe(_ => Configure(Home.SelectedGame.Value)),
            Home.LaunchSelectedGameCommand.WithLatestFrom(Home.SelectedGame, (_, game) => game)
                .WhereNotNull().SubscribeAwait((game, _) => Launch(game), AwaitOperation.Drop),
            // Once the user leaves a page its draft can no longer change the shared launcher.
            Current.Select(page => page is SettingsPageViewModel settings
                    ? settings.Edits
                    : Observable.Empty<LauncherEdit>())
                .Switch().Subscribe(Commit));
    }

    internal void Back()
    {
        if (Current.Value is SettingsPageViewModel { IsAboutOpen.CurrentValue: true } settings)
            settings.CloseAbout.Execute(default);
        else
            Current.Value = Home;
    }

    internal void CustomizeDot()
    {
        if (Current.Value is not SettingsPageViewModel) Configure(null);
        if (Current.Value is not SettingsPageViewModel settings) return;
        settings.CloseAbout.Execute(default);
        settings.ShowDotSettings.Value = true;
    }

    private void Configure(GameEntryViewModel? game)
    {
        if (game != null && _launcher.Value.Path.Length == 0)
        {
            if (_dialogs.PickExecutable() is { } path)
                Commit(new(new(path, ExternalLauncherConfiguration.GamePathPlaceholder), game));
            return;
        }

        Current.Value = new SettingsPageViewModel(_launcher.Value, game, Home.GameItems, Dot, _dialogs, Run);
    }

    private void Commit(LauncherEdit edit)
    {
        _launcher.Value = edit.Launcher;
        if (edit.Game != null) edit.Game.External.Value = true;
    }

    private async ValueTask Launch(GameEntryViewModel game)
    {
        if (Home.Running.Value)
        {
            await Run(new ExistingGame(game.Path));
            return;
        }

        var launcher = game.External.Value ? _launcher.Value : null;
        if (launcher is { IsValid: false })
        {
            Configure(game);
            return;
        }
        await Run(new StartGame(game.Snapshot(), launcher));
    }

    internal Task LaunchGameAsync(GameEntry requested)
    {
        // An explicit shortcut supplies its own arguments and working directory for this launch only.
        var game = Home.FindGame(requested.Path)?.Snapshot() ?? requested;
        if (requested.Arguments != null)
            game = game with { Arguments = requested.Arguments, WorkingDirectory = requested.WorkingDirectory };
        return Run(new StartGame(game, game.External ? _launcher.Value : null));
    }

    private async Task Run(LaunchRequest request)
    {
        if (Home.Busy.Value) return;
        Home.Busy.Value = true;
        try { await _launch(request); }
        catch (OperationCanceledException) { }
        catch (Exception e) { await _dialogs.ShowMessageAsync(Strings.HomeLaunchFailedTitle, e.Message); }
        finally { Home.Busy.Value = false; }
    }

    public AppSettings GetSettings() => new()
    {
        Games = [.. Home.GameItems.Select(g => g.Snapshot())],
        ExternalLauncherPath = _launcher.Value.Path,
        ExternalLauncherArgs = _launcher.Value.Arguments,
        SelectedPath = Home.SelectedGame.Value?.Path,
        Tools = Home.Tools.CurrentValue,
        LegacyDot = Dot.LegacyDot.Value,
        Assistive = Dot.Snapshot(),
        Dock = Dock.Value
    };

    public void Dispose() => _subscriptions.Dispose();
}
