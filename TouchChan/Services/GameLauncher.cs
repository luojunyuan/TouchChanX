using System.Diagnostics;
using System.IO;
using TouchChan.Models;

namespace TouchChan.Services;

internal static class GameLauncher
{
    internal static ProcessStartInfo Prepare(StartGame start)
    {
        var (game, launcher) = start;
        if (!GamePath.IsExecutable(game.Path)) throw new FileNotFoundException(Strings.MissingGame, game.Path);
        if (launcher is { IsValid: false }) throw new InvalidOperationException(Strings.LauncherInvalid);

        var file = launcher?.Path ?? game.Path;
        var info = new ProcessStartInfo(file)
        {
            UseShellExecute = false,
            WorkingDirectory = launcher == null && Directory.Exists(game.WorkingDirectory)
                ? game.WorkingDirectory : Path.GetDirectoryName(file)!,
            Arguments = launcher?.FormatArguments(game.Path) ?? game.Arguments ?? ""
        };
        if (game.HighDpi)
        {
            info.Environment.TryGetValue("__COMPAT_LAYER", out var current);
            info.Environment["__COMPAT_LAYER"] = $"{current} HighDpiAware".Trim();
        }
        return info;
    }

    public static async Task<nint> OpenAsync(LaunchRequest request, CancellationToken cancel, Action? starting = null)
    {
        cancel.ThrowIfCancellationRequested();
        var path = request.Path;
        var existing = WindowsApi.FindGame(path);
        // An attach/return click must never start a new process if the window just closed.
        if (existing != 0 || request is not StartGame start) return existing;
        var info = Prepare(start);
        cancel.ThrowIfCancellationRequested();
        starting?.Invoke();
        using var process = Process.Start(info) ?? throw new InvalidOperationException(Strings.HomeLaunchFailedTitle);
        // Launchers and bootstrap executables need not own the final game window.
        for (var i = 0; i < 200; ++i)
        {
            await Task.Delay(150, cancel);
            var window = WindowsApi.FindGame(path, (uint)process.Id);
            if (window != 0) return window;
        }
        throw new TimeoutException(Strings.NoGameWindow);
    }
}
