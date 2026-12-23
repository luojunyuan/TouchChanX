using System.Windows.Interop;
using System.Windows.Threading;
using R3;
using TouchChan.Models;
using TouchChan.Overlays;
using TouchChan.Views;
using Windows.Win32;
using static TouchChan.Services.WindowsApi;

namespace TouchChan.Services;

/// <summary>One process-wide input registration and one monitor HUD, with an independent dot per game.</summary>
internal sealed class GameWorkspace : IDisposable
{
    private readonly Dictionary<string, GameSession> _games = [with(StringComparer.OrdinalIgnoreCase)];
    private readonly Subject<Unit> _customize = new();
    internal Observable<Unit> Customize => _customize;
    private readonly Subject<Unit> _sessionsChanged = new();
    private readonly Subject<Exception> _inputErrors = new();
    private readonly HudWindow _hud = new();
    private readonly HwndSource _library;
    private readonly DispatcherSynchronizationContext _ui;
    private readonly ReadOnlyReactiveProperty<ToolOptions> _tools;
    private readonly ReadOnlyReactiveProperty<AssistiveOptions> _assistive;
    private readonly ReactiveProperty<DockPosition> _dock;
    private readonly IDisposable _subscriptions;

    internal bool HasGames => _games.Count != 0;
    internal Observable<Unit> SessionsChanged => _sessionsChanged;
    internal Observable<Exception> InputErrors => _inputErrors;

    internal GameWorkspace(HwndSource library, ReadOnlyReactiveProperty<ToolOptions> tools,
        ReadOnlyReactiveProperty<AssistiveOptions> assistive, ReactiveProperty<DockPosition> dock)
    {
        _library = library;
        _ui = new(library.Dispatcher);
        _tools = tools;
        _assistive = assistive;
        _dock = dock;

        var running = _sessionsChanged.Select(_ => HasGames).Prepend(false).DistinctUntilChanged();
        var input = new GameTouchInput(library, InputTarget);
        var gestures = Observable.CombineLatest(running, tools, static (playing, options) =>
                (Tap: playing && options.Tap, Gestures: playing && options.Gestures))
            .DistinctUntilChanged()
            .Select(enabled => input.Observe(enabled.Tap, enabled.Gestures))
            .Switch();

        _subscriptions = Disposable.Combine(
            gestures.Subscribe(action =>
            {
                _hud.Gesture(action);
                RefreshHud();
            }, _inputErrors.OnNext, _ => { }),
            running.Select(active => active
                    ? Observable.Interval(TimeSpan.FromMilliseconds(200)).ObserveOn(_ui)
                    : Observable.Empty<Unit>())
                .Switch().Subscribe(_ => Poll()),
            assistive.Skip(1).Subscribe(value =>
            {
                foreach (var game in _games.Values) game.SetAssistive(value);
            }),
            Observable.Merge(_sessionsChanged, tools.Select(t => t.Battery).DistinctUntilChanged().AsUnitObservable(),
                    library.Event().DisplayChanged.Where(_ => !HasGames && tools.CurrentValue.Battery))
                .Subscribe(_ => RefreshHud()));
    }

    /// <summary>Changing selection, leaving the library or starting a game cancels the previous watch.</summary>
    internal Observable<GameActivity> ObserveActivity(Observable<string?> selection, Observable<Unit> activated)
    {
        var refresh = Observable.Merge(activated, _sessionsChanged,
            Observable.Interval(TimeSpan.FromSeconds(1)).ObserveOn(_ui)).Prepend(Unit.Default);
        return selection.DistinctUntilChanged()
            .Select(path => path == null ? Observable.Empty<GameActivity>() : refresh.Select(_ => Activity(path)))
            .Switch().DistinctUntilChanged();
    }

    private GameActivity Activity(string path) => WindowFor(path) != 0 ? GameActivity.Attached
        : FindGame(path) != 0 ? GameActivity.Detected : GameActivity.Stopped;

    private nint WindowFor(string path) => _games.GetValueOrDefault(path)?.Window ?? 0;

    /// <returns>The process start time for a newly attached game only.</returns>
    internal async Task<DateTimeOffset?> LaunchAsync(LaunchRequest request, CancellationToken token)
    {
        var path = request.Path;
        if (_games.TryGetValue(path, out var attached) && attached.Window != 0)
        {
            attached.ReturnToGame();
            return null;
        }

        using var splash = new GameSplash(_library.Handle);
        var hwnd = await GameLauncher.OpenAsync(request, token, splash.Show);
        token.ThrowIfCancellationRequested();
        if (hwnd == 0) return null;

        var session = new GameSession(path, _dock.Value, _assistive.CurrentValue, value => _dock.Value = value,
            RefreshHud, () => _customize.OnNext(Unit.Default));
        try { session.Attach(hwnd); }
        catch
        {
            session.Dispose();
            throw;
        }

        if (_games.Remove(path, out var previous)) previous.Dispose();
        _games.Add(path, session);
        Activate(hwnd);
        _sessionsChanged.OnNext(Unit.Default);
        return session.StartedAt();
    }

    private void Poll()
    {
        bool removed = false;
        // Dictionary permits removing the current entry during enumeration.
        foreach (var (path, game) in _games)
        {
            if (game.Poll()) continue;
            _games.Remove(path);
            game.Dispose();
            removed = true;
        }
        if (removed) _sessionsChanged.OnNext(Unit.Default);
        else RefreshHud();
    }

    private GameSession? ForegroundGame()
    {
        var foreground = PInvoke.GetForegroundWindow();
        if (foreground.IsNull || PInvoke.IsIconic(foreground)) return null;
        foreach (var game in _games.Values)
            if (game.Owns(foreground)) return game;
        return null;
    }

    private nint InputTarget() => ForegroundGame() is { BlocksGame: false } game ? game.Window : 0;

    private void RefreshHud()
    {
        var active = HasGames ? ForegroundGame() : null;
        var target = active?.Window ?? _library.Handle;
        System.Drawing.Rectangle client = default;
        var shade = active is { Shade: > 0 } && TryClient(target, out client) ? active.Shade : 0;
        _hud.Update(Display(target), client, _tools.CurrentValue.Battery, shade);
    }

    public void Dispose()
    {
        _subscriptions.Dispose();
        _sessionsChanged.Dispose();
        _customize.Dispose();
        _inputErrors.Dispose();
        foreach (var game in _games.Values) game.Dispose();
        _games.Clear();
        if (!_hud.Destroyed) _hud.Close();
    }
}
