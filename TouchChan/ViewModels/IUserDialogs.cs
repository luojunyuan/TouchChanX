namespace TouchChan.ViewModels;

public interface IUserDialogs
{
    string[] PickGames();
    string? PickExecutable();
    Task<string?> RenameGameAsync(string name);
    Task<string?> PickTestGameAsync(ExternalLauncherTestViewModel model);
    Task ShowMessageAsync(string title, string message);
}

