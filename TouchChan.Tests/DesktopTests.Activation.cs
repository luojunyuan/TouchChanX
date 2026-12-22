using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using Windows.Win32.Foundation;
using static TouchChan.Tests.Program;
using static Windows.Win32.PInvoke;
using static Windows.Win32.UI.WindowsAndMessaging.SET_WINDOW_POS_FLAGS;
using Point = System.Drawing.Point;

namespace TouchChan.Tests;

internal sealed partial class DesktopTests
{
    internal async Task Reveal()
    {
        var library = (MainWindow)app.MainWindow;
        var hwnd = new WindowInteropHelper(library).Handle;
        library.Left = 12;
        library.Top = 45;
        library.Width = 620;
        library.Height = 530;
        using var launcher = Process.Start(new ProcessStartInfo(Self)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            ArgumentList = { "--cover", signal }
        })!;
        try
        {
            for (int i = 0; i < 60 && launcher.MainWindowHandle == 0; i++)
            {
                await Task.Delay(50);
                launcher.Refresh();
            }
            var cover = launcher.MainWindowHandle;
            Check(cover != 0 && TryClient(cover, out _), "foreground launcher created");
            async Task Reopen(string scenario, WindowState expected = WindowState.Normal)
            {
                await Task.Delay(350);
                RaiseFixture(cover);
                await Task.Delay(160);
                TryClient(cover, out var client);
                var point = new Point(client.Left + 80, client.Top + 110);
                Check(WindowFromPoint(point) == cover, $"launcher covers the library when {scenario}");
                await TestTouch.Perform(cover, cover, point);
                for (int i = 0; i < 80 && GetForegroundWindow() != hwnd; i++) await Task.Delay(50);
                await Task.Delay(200);
                Check(GetForegroundWindow() == hwnd && WindowFromPoint(point) == hwnd && library.IsActive &&
                      library.WindowState == expected && app.Windows.OfType<MainWindow>().Single() == library,
                      $"reopening brings the existing window to the foreground when {scenario}");
                Check(!library.Topmost && (ExtendedStyle(hwnd) & 8) == 0, "library stays unpinned");
            }

            SetWindowPos(new HWND(hwnd), HWND.HWND_BOTTOM, 0, 0, 0, 0, SWP_NOSIZE | SWP_NOMOVE | SWP_NOACTIVATE);
            await Reopen("behind other windows");
            var page = Find<HomePage>(library).Single();
            var tools = (Button)page.FindName("ToolsButton");
            var panel = (Border)page.FindName("ToolsPanel");
            tools.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Check(panel.IsKeyboardFocusWithin, "opening tools moves keyboard focus into the flyout");
            panel.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(panel), 0, Key.Escape)
            { RoutedEvent = Keyboard.PreviewKeyDownEvent });
            Check(tools.IsKeyboardFocused && !panel.IsVisible, "Escape restores keyboard focus to the invoker");

            var model = (MainWindowViewModel)library.DataContext;
            model.Home.SettingsCommand.Execute(default);
            await Task.Delay(200);
            var settings = Find<SettingsPage>(library).Single();
            var card = (Button)settings.FindName("AboutCard");
            var link = (Button)settings.FindName("SettingsLink");
            card.BringIntoView();
            await Task.Delay(300);
            var tap = card.PointToScreen(new(card.ActualWidth / 2, card.ActualHeight / 2));
            await TestTouch.Perform(hwnd, hwnd, new((int)tap.X, (int)tap.Y));
            await Task.Delay(260);
            Check(link.IsVisible && link.IsKeyboardFocused, "touch opens About and focuses the parent breadcrumb");
            link.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(link), 0, Key.Escape)
            { RoutedEvent = Keyboard.PreviewKeyDownEvent });
            await Task.Delay(220);
            Check(!link.IsVisible && card.IsKeyboardFocused, "Escape returns focus to the About card");
            model.Back();

            library.WindowState = WindowState.Minimized;
            await Reopen("minimized");
            library.Hide();
            await Reopen("hidden");
            library.WindowState = WindowState.Maximized;
            await Task.Delay(300);
            library.WindowState = WindowState.Minimized;
            await Reopen("minimized from maximized", WindowState.Maximized);
        }
        finally
        {
            launcher.CloseMainWindow();
            await launcher.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5));
        }
    }
}
