using System.IO;
using R3;
using TouchChan.Models;
using static TouchChan.Models.ExternalLauncherConfiguration;

namespace TouchChan.ViewModels;

internal sealed record LauncherEdit(LauncherSettings Launcher, GameEntryViewModel? Game);

public sealed class SettingsPageViewModel
{
    internal ReactiveProperty<bool> ShowDotSettings { get; } = new();
    public AssistiveSettingsViewModel Dot { get; }
    public BindableReactiveProperty<string> PathText { get; }
    public BindableReactiveProperty<string> Arguments { get; }
    public BindableReactiveProperty<string> Preview { get; }
    public BindableReactiveProperty<string> Error { get; }
    public BindableReactiveProperty<bool> Valid { get; }
    public string Scope { get; }
    public bool Advanced { get; }
    public ReactiveCommand Browse { get; }
    public ReactiveCommand Insert { get; }
    public ReactiveCommand Test { get; }
    public AboutPageViewModel About { get; }
    public ReactiveCommand OpenAbout { get; } = new();
    public ReactiveCommand CloseAbout { get; } = new();

    internal ReadOnlyReactiveProperty<bool> IsAboutOpen { get; }
    internal Observable<LauncherEdit> Edits { get; }

    internal SettingsPageViewModel(LauncherSettings launcher, GameEntryViewModel? game, IReadOnlyList<GameEntryViewModel> games,
        AssistiveSettingsViewModel dot,
        IUserDialogs dialogs, Func<LaunchRequest, Task> test)
    {
        Dot = dot;
        About = new(dialogs);
        IsAboutOpen = OpenAbout.Select(_ => true).Merge(CloseAbout.Select(_ => false))
            .ToReadOnlyReactiveProperty(false);
        Scope = game == null ? Strings.SharedLauncher : string.Format(Strings.ConfigureForGame, game.Name.Value);
        PathText = new(launcher.Path);
        Arguments = new(launcher.Arguments);
        Advanced = launcher.Arguments != GamePathPlaceholder;
        var sample = game?.Path ?? games.FirstOrDefault()?.Path ?? "Game.exe";
        var edits = Observable.CombineLatest(PathText, Arguments, (file, arguments) =>
        {
            var error = file.Length > 0 && !GamePath.IsExecutable(file) ? Strings.LauncherPathInvalid :
                AreArgumentsValid(arguments) ? "" : Strings.LauncherArgumentsInvalid;
            return (Launcher: new LauncherSettings(file, arguments), Error: error, Valid: file.Length != 0 && error.Length == 0);
        }).ToReadOnlyReactiveProperty();
        Valid = edits.Select(edit => edit.Valid).ToBindableReactiveProperty(false);
        Error = edits.Select(edit => edit.Error).ToBindableReactiveProperty("");
        Preview = edits.Select(edit => edit.Valid
            ? $"\"{edit.Launcher.Path}\" {edit.Launcher.FormatArguments(sample)}" : "")
            .ToBindableReactiveProperty("");

        // Opening settings is read-only. Invalid drafts never replace the last working launch command.
        Edits = edits.Skip(1).Where(edit => edit.Valid).Select(edit => new LauncherEdit(edit.Launcher, game));
        Browse = new(_ =>
        {
            if (dialogs.PickExecutable() is { } file) PathText.Value = file;
        });
        Insert = new(_ =>
        {
            if (!HasGamePathPlaceholder(Arguments.Value))
                Arguments.Value = $"{Arguments.Value} {GamePathPlaceholder}".Trim();
        });
        Test = new(async (_, _) =>
        {
            if (!Valid.Value) return;
            var picker = new ExternalLauncherTestViewModel(games, dialogs);
            if (game != null && picker.Games.Contains(game)) picker.SelectedGame.Value = game;
            var selected = await dialogs.PickTestGameAsync(picker);
            if (selected == null) return;
            var entry = games.FirstOrDefault(g => g.Path == selected)?.Snapshot()
                ?? new GameEntry(selected, Path.GetFileNameWithoutExtension(selected));
            await test(new StartGame(entry, edits.CurrentValue.Launcher));
        }, awaitOperation: AwaitOperation.Drop);
    }
}
