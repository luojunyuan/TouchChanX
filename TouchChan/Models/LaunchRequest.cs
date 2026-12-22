namespace TouchChan.Models;

internal enum GameActivity { Stopped, Detected, Attached }

internal sealed record ExistingGame(string Path);
internal sealed record StartGame(GameEntry Game, LauncherSettings? Launcher = null);

/// <summary>Attach and return requests never carry a command that could start a new process.</summary>
internal readonly union LaunchRequest(ExistingGame, StartGame)
{
    internal string Path => this switch
    {
        ExistingGame existing => existing.Path,
        StartGame start => start.Game.Path
    };
}
