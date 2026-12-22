using R3;
using TouchChan.Models;

namespace TouchChan.ViewModels;

public sealed class ExternalLauncherTestViewModel
{
    public IReadOnlyList<GameEntryViewModel> Games { get; }
    public BindableReactiveProperty<GameEntryViewModel?> SelectedGame { get; }
    public BindableReactiveProperty<string> TestGamePath { get; } = new("");
    public BindableReactiveProperty<bool> CanStart { get; }
    public ReactiveCommand BrowseCommand { get; }

    public ExternalLauncherTestViewModel(IEnumerable<GameEntryViewModel> games, IUserDialogs dialogs)
    {
        Games = [.. games.Where(game => GamePath.IsExecutable(game.Path))];
        SelectedGame = new(Games.FirstOrDefault());
        SelectedGame.WhereNotNull().Subscribe(game => TestGamePath.Value = game.Path);
        CanStart = TestGamePath.Select(GamePath.IsExecutable).ToBindableReactiveProperty(false);
        BrowseCommand = new(_ =>
        {
            if (dialogs.PickExecutable() is not { } path)
                return;

            SelectedGame.Value = null;
            TestGamePath.Value = path;
        });
    }
}
