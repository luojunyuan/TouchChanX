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
            await Task.Delay(180);
            var toggle = (Avaron.UI.Xaml.Controls.ToggleSwitch)page.FindName("TapSwitch");
            var togglePoint = toggle.PointToScreen(new(20, toggle.ActualHeight / 2));
            await TestTouch.Perform(hwnd, hwnd, new((int)togglePoint.X, (int)togglePoint.Y));
            await Task.Delay(160);
            Check(toggle.IsOn && panel.IsVisible, "touch toggles Avaron switch without closing tools");
            var label = (Label)page.FindName("TapLabel");
            var labelPoint = label.PointToScreen(new(48, label.ActualHeight / 2));
            await TestTouch.Perform(hwnd, hwnd, new((int)labelPoint.X, (int)labelPoint.Y));
            await Task.Delay(160);
            Check(!toggle.IsOn && panel.IsVisible, "touching the tool label toggles it back");
            panel.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(panel), 0, Key.Escape)
            { RoutedEvent = Keyboard.PreviewKeyDownEvent });
            Check(tools.IsKeyboardFocused && !panel.IsVisible, "Escape restores keyboard focus to the invoker");

            var model = (MainWindowViewModel)library.DataContext;
            model.Home.SettingsCommand.Execute(default);
            await Task.Delay(200);
            var settings = Find<SettingsPage>(library).Single();
            var customize = (Avaron.UI.Xaml.Controls.SettingsExpander)settings.FindName("TouchOptions");
            customize.IsExpanded = true;
            await Task.Delay(260);
            var editor = Find<MenuEditor>(customize).Single();
            var firstSlot = Find<MenuPreview>(editor).First();
            var scroller = (ScrollViewer)settings.FindName("SettingsList");
            var iconOffset = firstSlot.TranslatePoint(new(0, 38), scroller);
            scroller.ScrollToVerticalOffset(scroller.VerticalOffset + iconOffset.Y - scroller.ViewportHeight / 2);
            await Task.Delay(330);
            var iconPoint = firstSlot.PointToScreen(new(firstSlot.ActualWidth / 2, 38));
            Console.WriteLine($"Editor {iconPoint} library {hwnd} receiver {WindowFromPoint(new((int)iconPoint.X, (int)iconPoint.Y))}");
            await TestTouch.Perform(hwnd, hwnd, new((int)iconPoint.X, (int)iconPoint.Y));
            await Task.Delay(280);
            Check(editor.Picker is { IsOpen: true }, "touch an editor icon to choose a command");
            var picker = editor.Picker!;
            var item = picker.Items.OfType<MenuItem>().Single(choice => Equals(choice.Header, Strings.MenuDevice));
            var destination = item.PointToScreen(new(item.ActualWidth / 2, item.ActualHeight / 2));
            var popup = ((HwndSource)PresentationSource.FromVisual(item)).Handle;
            await TestTouch.Perform(popup, popup, new((int)destination.X, (int)destination.Y));
            await Task.Delay(480);
            Check(model.Dot.Slots.Value[0].Label == Strings.MenuDevice && model.Dot.Slots.Value[2].Label == Strings.MenuGame &&
                AppSettings.Load(fileName).Assistive.Menu is ["Device", "Screenshot", "Game", ..],
                "editing swaps icons and persists their command IDs");
            model.Dot.Reset.Execute(default);
            customize.IsExpanded = false;
            await Task.Delay(220);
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
