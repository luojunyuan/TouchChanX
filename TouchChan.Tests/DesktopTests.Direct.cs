using System.Diagnostics;
using System.IO;
using System.Windows.Interop;
using Avaron.UI.Xaml.Controls;
using Windows.Win32.Foundation;
using WindowsShortcutFactory;
using static TouchChan.Tests.Program;
using static Windows.Win32.PInvoke;

namespace TouchChan.Tests;

internal sealed partial class DesktopTests
{
    internal async Task Direct(string game)
    {
        var win = (MainWindow)app.MainWindow;
        var home = ((MainWindowViewModel)win.DataContext).Home;
        var second = Path.Combine(AppContext.BaseDirectory, $"TouchChan 临时游戏 {Guid.NewGuid():N}.exe");
        var shortcut = Path.GetFullPath(Path.Combine(output, "临时启动 副本.lnk"));
        File.Copy(Self, second);
        try
        {
            Check(!win.IsVisible && !win.IsLoaded, "a game argument starts without displaying the library");
            await WaitForDots(1);
            var first = app.Windows.OfType<AssistiveWindow>().Single();
            Check(OwnerOf(new WindowInteropHelper(first).Handle) == FindGame(game) &&
                !win.IsVisible && FindSplash() == 0, "cold start attaches to the requested executable");
            var played = home.GameItems[1].LastPlayedAt.Value;
            Check(played != null && home.SelectedGame.Value == home.GameItems[0], "argument launch records the correct game");

            async Task Forward(string path)
            {
                using var child = Process.Start(new ProcessStartInfo(Self)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WorkingDirectory = Path.GetDirectoryName(path)!,
                    ArgumentList = { "--show", signal, Path.GetFileName(path) }
                })!;
                await child.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(7));
                Check(child.ExitCode == 0, "secondary handed off a relative path and exited");
            }

            using (var link = new WindowsShortcut
            {
                Path = second, Arguments = "--fixture", WorkingDirectory = Path.GetDirectoryName(second)
            }) link.Save(shortcut);
            await Forward(shortcut);
            await WaitForDots(2);
            Check(!win.IsVisible && app.Windows.OfType<AssistiveWindow>().Any(dot =>
                OwnerOf(new WindowInteropHelper(dot).Handle) == FindGame(second)), "forwarded shortcut starts a second game");
            await Forward(game);
            await Task.Delay(300);
            Check(!win.IsVisible && app.Windows.OfType<AssistiveWindow>().Count() == 2 &&
                app.Windows.OfType<AssistiveWindow>().Contains(first) && home.GameItems[1].LastPlayedAt.Value == played,
                "an already attached game retains its dot and play date");
            var missing = Path.Combine(Path.GetDirectoryName(shortcut)!, $"{Guid.NewGuid():N}.exe");
            await Forward(missing);
            for (int i = 0; i < 30 && !Find<ContentDialog>(win).Any(); i++) await Task.Delay(60);
            var error = Find<ContentDialog>(win).SingleOrDefault();
            Check(win.IsVisible && error?.Content is string message && message.Contains(missing) &&
                home.GameItems[1].LastPlayedAt.Value == played, "a missing game reveals the error without changing play history");
            error!.Hide();
            await Task.Delay(300);
            win.Close();
            using var reveal = StartSecondInstance(signal);
            await reveal.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(7));
            await Task.Delay(400);
            var settings = AppSettings.Load(fileName);
            Check(win.IsVisible && app.Windows.OfType<MainWindow>().Single() == win &&
                settings.Games.Length == 2 && settings.Games[1].LastPlayedAt == played,
                "no-argument activation opens the same library without adding the temporary game");
        }
        finally
        {
            if (!win.IsVisible) win.Reveal();
            foreach (var path in new[] { game, second })
            {
                var hwnd = FindGame(path);
                if (hwnd == 0) continue;
                using var fixture = Process.GetProcessById((int)ProcessId(hwnd));
                PostMessage(new HWND(hwnd), WM_CLOSE, default, default);
                await fixture.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5));
            }
            File.Delete(shortcut);
            File.Delete(second);
        }
        await WaitForDots(0);
    }
}
