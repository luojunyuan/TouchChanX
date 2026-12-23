using System.IO;
using R3;
using WindowsShortcutFactory;
using static TouchChan.Tests.Program;

namespace TouchChan.Tests;

internal static class LibraryTests
{
    private sealed class LauncherPicker : IUserDialogs
    {
        internal string? Selected;
        public string? PickExecutable() => Selected;
        public string[] PickGames() => throw new NotSupportedException();
        public Task<string?> RenameGameAsync(string name) => throw new NotSupportedException();
        public Task<string?> PickTestGameAsync(ExternalLauncherTestViewModel model) => throw new NotSupportedException();
        public Task ShowMessageAsync(string title, string message) => throw new NotSupportedException();
    }

    internal static void Run(Action<bool, string> check)
    {
        LaunchOptions(check);
        Startup(check);
        Shortcut(check);
        Subscriptions(check);
    }

    private static void Startup(Action<bool, string> check)
    {
        check(StartupRequest.GamePath([]) == null, "no arguments opens the library");
        const string relative = @"游戏 目录\startup.LNK";
        check(StartupRequest.GamePath([relative]) == Path.GetFullPath(relative), "paths resolve before forwarding");
        check(StartupRequest.GamePath(["touchchanx://launch/?path=" + Uri.EscapeDataString(Self)]) == Self,
            "old launch URI argument");
        foreach (var args in new string[][] { [""], ["wrong.txt"], ["one.exe", "two.exe"], ["one.exe\ntwo.exe"] })
        {
            try { StartupRequest.GamePath(args); throw new InvalidOperationException("Invalid launch argument accepted"); }
            catch (ArgumentException ex) { check(ex.Message == Strings.GameArgumentHint, "reject invalid launch argument"); }
        }

        var saved = new GameEntry(Self, "Saved") { HighDpi = false, External = true, Arguments = "--saved" };
        var config = new AppSettings { Games = [new("First.exe", "First"), saved], ExternalLauncherPath = Self };
        List<LaunchRequest> requests = [];
        using var model = new MainWindowViewModel(config, new LauncherPicker(), request =>
        {
            requests.Add(request);
            return Task.CompletedTask;
        });
        model.LaunchGameAsync(new(Self, "Direct")).GetAwaiter().GetResult();
        model.LaunchGameAsync(new(Self, "Link") { Arguments = "--shortcut", WorkingDirectory = "Games" }).GetAwaiter().GetResult();
        model.LaunchGameAsync(new("Other.exe", "Other")).GetAwaiter().GetResult();
        check(requests is [StartGame { Game: { HighDpi: false, Arguments: "--saved" }, Launcher: not null },
                StartGame { Game: { Arguments: "--shortcut", WorkingDirectory: "Games" } },
                StartGame { Game.HighDpi: true, Launcher: null }] &&
            model.GetSettings().Games[1] == saved && model.Home.GameItems.Count == 2 && model.Home.SelectedGame.Value?.Name.Value == "First",
            "direct launch uses saved options and keeps one-off arguments out of the library");
    }

    private static void LaunchOptions(Action<bool, string> check)
    {
        var game = new GameEntry(Self, "Test");
        var direct = GameLauncher.Prepare(new(game));
        check(direct.Environment["__COMPAT_LAYER"]!.Contains("HighDpiAware"), "default DPI");
        var info = GameLauncher.Prepare(new(game with { HighDpi = false }, new(Self, "--launch {GamePath}")));
        info.Environment.TryGetValue("__COMPAT_LAYER", out var layer);
        check(layer == Environment.GetEnvironmentVariable("__COMPAT_LAYER") &&
              info.Arguments == $"--launch \"{Self}\"", "per-game DPI off and quoted path");
        check(!ExternalLauncherConfiguration.AreArgumentsValid("\"{GamePath}\"") &&
              !ExternalLauncherConfiguration.AreArgumentsValid("--play"), "invalid arguments");
        var dialog = new LauncherPicker();
        List<LaunchRequest> requests = [];
        Task Launch(LaunchRequest request)
        {
            requests.Add(request);
            return Task.CompletedTask;
        }
        using var model = new MainWindowViewModel(new AppSettings { Games = [game, new("Another.exe", "Another")] },
            dialog, Launch);
        model.Home.ConfigureCommand.Execute(default);
        check(model.GetSettings().ExternalLauncherPath == "" && !model.Home.GameItems[0].External.Value, "cancel executable picker");
        dialog.Selected = Self;
        model.Home.ConfigureCommand.Execute(default);
        var snapshot = model.GetSettings();
        check(snapshot.ExternalLauncherArgs == "{GamePath}" && snapshot.ExternalLauncherPath == Self &&
              snapshot.Games[0].External && !snapshot.Games[1].External && model.Current.Value == model.Home, "single-step configuration for one game");
        model.Home.LaunchSelectedGameCommand.Execute(default);
        model.Home.Activity.Value = GameActivity.Detected;
        model.Home.LaunchSelectedGameCommand.Execute(default);
        model.Home.Activity.Value = GameActivity.Attached;
        model.Home.LaunchSelectedGameCommand.Execute(default);
        check(requests is [StartGame { Launcher: not null }, ExistingGame, ExistingGame],
            "only the start button carries a launch command");

        var legacy = System.Text.Json.JsonSerializer.Deserialize("""{"Games":[{"Path":"First.exe","Name":"First"}],"ExternalLauncherEnabled":true}""",
            SettingsJsonContext.Default.AppSettings)!;
        using var legacyModel = new MainWindowViewModel(legacy, dialog, _ => Task.CompletedTask);
        var migrated = legacyModel.GetSettings();
        check(migrated.Games.Single() is { External: true, HighDpi: true } && !migrated.ExternalLauncherEnabled, "legacy launch options");
        check(migrated.Games.Single().LastPlayedAt == null && legacyModel.Home.GameSummary.Value == Strings.NeverPlayed,
            "old libraries do not invent a play date");
        check(!new AppSettings().LegacyDot && !migrated.LegacyDot, "new and legacy settings default to a circle");
        check(migrated.Assistive is { Menu.Length: 6, IdleOpacity: .4, DoubleTap: null },
            "older settings get the same assistive defaults");
        check(TouchMenus.From(["Device", "Device"]) == TouchMenus.Default &&
              TouchMenus.From(["MissingCommand"]) == TouchMenus.Default, "invalid menu restores accessible defaults");
    }

    private static void Shortcut(Action<bool, string> check)
    {
        var file = Path.Combine(Path.GetTempPath(), $"TouchChan 游戏 {Guid.NewGuid():N}.lnk");
        try
        {
            var workingDirectory = Path.TrimEndingDirectorySeparator(Path.GetTempPath());
            using (var link = new WindowsShortcut
            {
                Path = Self,
                Arguments = "--fixture \"%SystemRoot%\\测试 文件\"",
                WorkingDirectory = workingDirectory
            })
            {
                link.Save(file);
            }

            using var model = new MainWindowViewModel(new(), new LauncherPicker(), _ => Task.CompletedTask);
            model.Home.AddBunchGamesCommand.Execute([file, Self]);
            var imported = model.GetSettings().Games.Single();
            check(imported.Path == Self && imported.WorkingDirectory == workingDirectory,
                "importing a shortcut and its executable keeps one game with the shortcut working directory");
            var start = GameLauncher.Prepare(new(imported));
            check(start.Arguments == $"--fixture \"{Environment.GetEnvironmentVariable("SystemRoot")}\\测试 文件\"" &&
                start.WorkingDirectory == workingDirectory, "shortcut launch preserves quoting and expands variables");

            using (var broken = new WindowsShortcut { Path = Path.ChangeExtension(file, ".exe") })
                broken.Save(file);
            check(GamePath.Resolve(file) == null, "shortcut to a missing executable is ignored");
            File.WriteAllText(file, "invalid");
            check(GamePath.Resolve(file) == null, "malformed shortcut is ignored");
        }
        finally
        {
            File.Delete(file);
        }
        check(GamePath.Resolve(file) == null, "missing shortcut is ignored");
    }

    private static void Subscriptions(Action<bool, string> check)
    {
        var settings = new AppSettings
        {
            Games = [new(Self, "One"), new("Another.exe", "Two")],
            ExternalLauncherPath = Self
        };
        using var model = new MainWindowViewModel(settings, new LauncherPicker(), _ => Task.CompletedTask);
        var home = model.Home;
        var first = home.GameItems[0];
        var second = home.GameItems[1];
        List<string?> paths = [];
        using var activity = model.ActivityPath.Subscribe(paths.Add);
        int writes = 0;
        using var changes = model.Changes.Subscribe(_ => ++writes);

        home.SettingsCommand.Execute(default);
        var editor = (SettingsPageViewModel)model.Current.Value;
        editor.Arguments.Value = "--incomplete";
        check(writes == 0, "opening settings and invalid drafts do not schedule a save");
        editor.OpenAbout.Execute(default);
        check(editor.IsAboutOpen.CurrentValue && model.BackLabel.Value == Strings.BackToSettings,
            "About is a child of settings");
        model.Back();
        check(model.Current.Value == editor && !editor.IsAboutOpen.CurrentValue && model.BackLabel.Value == Strings.Back &&
            editor.Arguments.Value == "--incomplete" && writes == 0, "back from About keeps the draft without saving it");
        editor.Arguments.Value = "--relay {GamePath}";
        model.Back();
        editor.Arguments.Value = "--ignored {GamePath}";
        check(writes == 1 && model.GetSettings().ExternalLauncherArgs == "--relay {GamePath}",
            "leaving settings disconnects the previous launcher editor");

        home.Busy.Value = true;
        home.SelectedGame.Value = second;
        home.Busy.Value = false;
        home.SelectedGame.Value = first;
        check(paths.SequenceEqual([Self, null, Self, null, second.Path, Self]),
            "watch only the selected game while the library is ready");

        DateTimeOffset started = new(2025, 11, 9, 23, 55, 0, TimeSpan.Zero);
        int previous = writes;
        home.RecordPlay(second.Path.ToUpperInvariant(), started);
        check(writes == previous + 1 && home.GameSummary.Value == Strings.NeverPlayed &&
            model.GetSettings().Games[1].LastPlayedAt == started, "delayed attachment updates only its own game");
        home.RemoveSelectedGameCommand.Execute(default);
        check(home.GameSummary.Value == string.Format(Strings.LastPlayed, started.ToLocalTime()), "play date in local time");
        var before = writes;
        first.Name.Value = "Removed";
        first.HighDpi.Value = false;
        check(writes == before && home.SelectedGame.Value == second, "removed games stop triggering saves");
        second.HighDpi.Value = false;
        check(writes == before + 1 && !model.GetSettings().Games.Single().HighDpi, "remaining game still triggers a save");

        home.AddBunchGamesCommand.Execute([Self]);
        var added = home.SelectedGame.Value!;
        before = writes;
        added.Name.Value = "Added again";
        check(added.Path == Self && added != first && writes == before + 1, "re-adding a game creates one fresh subscription");
    }
}
