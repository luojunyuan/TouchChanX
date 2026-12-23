using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Avaron.UI.Xaml.Controls;
using static TouchChan.Tests.Program;
using WpfInput = System.Windows.Input;

namespace TouchChan.Tests;

internal sealed partial class DesktopTests
{
    internal async Task Library(bool visual)
    {
        var win = (MainWindow)app.MainWindow;
        var vm = (MainWindowViewModel)win.DataContext;
        var main = (FrameworkElement)win.Content;
        await Task.Delay(450);
        Check(main is Panel { Background: null or SolidColorBrush { Color.A: 0 } }, "main content leaves the system backdrop visible");
        Check(vm.Home.GameSummary.Value == Strings.NeverPlayed, "first play status");
        var played = DateTimeOffset.Now.AddDays(-2);
        vm.Home.RecordPlay(Self, played.ToUniversalTime());
        await Task.Delay(80);
        Shot(main, "home");
        Check(vm.Home.SelectedGame.Value?.Path == Self && Find<ListBoxItem>(main).Count() == 13, "library rendered");
        Check(Find<GameIcon>(main).Any(icon => icon.Source is BitmapSource { IsFrozen: true }),
            "game icons load into the library");
        var tile = Find<ListBoxItem>(main).First();
        Check(Equals(tile.ToolTip, Self) && !Find<TextBlock>(main).Any(t => t.IsVisible && t.Text == Self),
            "path is only shown in a tooltip");
        var size = tile.RenderSize;
        var initialWidth = win.Width;
        win.Width += 180;
        await Task.Delay(150);
        Check(size.Width > 0 && size.Width == size.Height && tile.RenderSize == size, "square tile stays fixed after widening");
        win.Width = initialWidth;
        await Task.Delay(150);
        var titleBar = Find<Avaron.UI.Xaml.Controls.TitleBar>(main).Single();
        var back = (Button)titleBar.Template.FindName("PART_Back", titleBar);
        Check(!back.IsVisible, "library hides title bar back button");
        var page = Find<HomePage>(main).First();
        void CheckLaunchCard()
        {
            var card = (SettingsCard)page.FindName("LaunchCard");
            var summary = (TextBlock)page.FindName("GameSummary");
            var list = (ListBox)page.FindName("GameList");
            var top = card.TranslatePoint(new(), page);
            Check(!card.IsClickEnabled && top.X >= 16 && page.ActualHeight - top.Y - card.ActualHeight >= 12 &&
                list.TranslatePoint(new(0, list.ActualHeight), page).Y <= top.Y,
                "floating card has edge insets and never covers the game list");
            Check(summary.IsVisible && summary.Text == vm.Home.GameSummary.Value && summary.ActualWidth > 125 &&
                summary.Text.Contains(played.ToString("d")), "selected game shows local play date");
        }
        CheckLaunchCard();
        var options = Find<Button>(page).First(x => AutomationProperties.GetName(x) == Strings.Options);
        void Press(ButtonBase b) => b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Press(options); await Task.Delay(100); Shot(main, "options");
        var box = Find<CheckBox>(page).First(b => b.Content?.ToString() == Strings.DpiOption);
        Check(box.IsChecked == true && box.IsVisible, "launch options open with DPI checked");
        Press(box);
        Check(box.IsVisible, "option switches leave the panel open");
        var escape = new WpfInput.KeyEventArgs(WpfInput.Keyboard.PrimaryDevice, PresentationSource.FromVisual(box), 0, WpfInput.Key.Escape)
        { RoutedEvent = WpfInput.Keyboard.PreviewKeyDownEvent };
        box.RaiseEvent(escape);
        Check(escape.Handled && !box.IsVisible && options.IsHitTestVisible, "Escape dismisses the panel and restores library input");
        box.SetCurrentValue(ToggleButton.IsCheckedProperty, false);
        Check(!vm.Home.GameItems.First().HighDpi.Value && vm.Home.GameItems[1].HighDpi.Value, "DPI toggled separately");
        box.SetCurrentValue(ToggleButton.IsCheckedProperty, true);
        vm.Home.SettingsCommand.Execute(default);
        await Task.Delay(260); Shot(main, "settings");
        Check(back.IsVisible && back.IsEnabled && System.Windows.Shell.WindowChrome.GetIsHitTestVisibleInChrome(back) &&
              AutomationProperties.GetName(back) == Strings.Back && Equals(back.ToolTip, Strings.Back),
              "settings uses interactive localized title bar back button");
        var config = (SettingsPageViewModel)vm.Current.Value;
        Check(Find<TextBlock>(main).Any(t => t.IsVisible && t.Text == Strings.Appearance) &&
              !Find<Button>(main).Any(b => Equals(b.Content, Strings.Save) || Equals(b.Content, Strings.Cancel)),
              "appearance is visible without a save bar");
        await About(main, back, small: false);
        config.PathText.Value = Self;
        config.Arguments.Value = "--relay";
        Check(!config.Valid.Value && config.Error.Value.Length > 0, "argument error");
        config.Insert.Execute(default);
        Check(config.Valid.Value && config.Preview.Value.EndsWith($"--relay \"{Self}\""), "launcher preview");
        await Task.Delay(480);
        var shared = AppSettings.Load(fileName);
        Check(shared.ExternalLauncherPath == Self && shared.ExternalLauncherArgs == "--relay {GamePath}" &&
              !shared.Games[0].External && vm.Current.Value == config, "shared settings auto-save without changing the game");
        Press(back); await Task.Delay(180);
        vm.Home.ConfigureCommand.Execute(default);
        await Task.Delay(360); Shot(main, "advanced");
        Check(!vm.Home.GameItems.First().External.Value, "opening game settings leaves launch mode unchanged");
        config = (SettingsPageViewModel)vm.Current.Value;
        config.Arguments.Value = "--alternate {GamePath}";
        config.Arguments.Value = "--relay {GamePath}";
        Press(back);
        await Task.Delay(150);
        page = Find<HomePage>(main).First();
        Press(Find<Button>(page).First(x => AutomationProperties.GetName(x) == Strings.Options));
        await Task.Delay(160); Shot(main, "configured");
        Check(vm.Home.GameItems.First().External.Value && !vm.Home.GameItems[1].External.Value, "edits enable launcher for selected game only");
        vm.Home.DirectCommand.Execute(default);
        Check(!vm.Home.GameItems.First().External.Value, "direct restored");
        vm.Home.SettingsCommand.Execute(default); await Task.Delay(150);
        ((SettingsPageViewModel)vm.Current.Value).Arguments.Value = "--incomplete";
        Press(back); await Task.Delay(180);
        Check(vm.Current.Value == vm.Home && !back.IsVisible && vm.GetSettings().ExternalLauncherArgs == "--relay {GamePath}",
              "title bar returns to library with the last valid arguments");
        page = Find<HomePage>(main).First();
        Press((Button)page.FindName("ToolsButton")); await Task.Delay(150); Shot(main, "tools");
        win.Width = win.MinWidth; win.Height = win.MinHeight; await Task.Delay(220); Shot(main, "small");
        Check(Find<ListBoxItem>(main).First().RenderSize == size, "narrow library wraps square tiles");
        var tools = (Border)page.FindName("ToolsPanel");
        var toolsButton = (Button)page.FindName("ToolsButton");
        var switches = Find<Avaron.UI.Xaml.Controls.ToggleSwitch>(tools).ToArray();
        var badge = Find<Avaron.UI.Xaml.Controls.InfoBadge>(toolsButton).Single();
        var tapLabel = (Label)page.FindName("TapLabel");
        void ClickLabel() => tapLabel.RaiseEvent(new WpfInput.MouseButtonEventArgs(WpfInput.Mouse.PrimaryDevice, 0, WpfInput.MouseButton.Left)
            { RoutedEvent = UIElement.MouseLeftButtonUpEvent });
        ClickLabel();
        Check(!vm.Home.Tap.Value && badge.Value == 2, "tool description toggles its switch");
        ClickLabel();
        Check(switches.Length == 3 && switches.All(toggle => toggle.IsOn) && badge.Value == 3, "Avaron tool switches and badge");
        foreach (var toggle in switches) toggle.SetCurrentValue(Avaron.UI.Xaml.Controls.ToggleSwitch.IsOnProperty, false);
        Check(badge.Visibility == Visibility.Collapsed, "empty badge collapses");
        foreach (var toggle in switches) toggle.SetCurrentValue(Avaron.UI.Xaml.Controls.ToggleSwitch.IsOnProperty, true);
        Check(badge.Value == 3 && badge.IsVisible, "badge follows live tool changes");
        Check(tools.IsVisible && !toolsButton.IsHitTestVisible, "tools panel owns pointer input");
        Press(Find<Button>(tools).First(x => Equals(AutomationProperties.GetName(x), Strings.Done)));
        Check(!tools.IsVisible && toolsButton.IsHitTestVisible, "close button dismisses the tools panel");
        CheckLaunchCard();
        Shot(main, "small-home");
        Press((Button)page.FindName("ManageButton"));
        var layer = (Grid)page.FindName("DismissLayer");
        Check(((Border)page.FindName("ManagePanel")).IsVisible, "manage panel opens after tools close");
        layer.RaiseEvent(new WpfInput.MouseButtonEventArgs(WpfInput.Mouse.PrimaryDevice, 0, WpfInput.MouseButton.Left)
        { RoutedEvent = UIElement.MouseLeftButtonDownEvent });
        Check(!layer.IsVisible && toolsButton.IsHitTestVisible, "outside press restores library input");
        if (visual)
        {
            MeasureAssistiveUpdates();
            vm.Home.SettingsCommand.Execute(default); await Task.Delay(180);
            Shot(main, "smallsettings");
            await About(main, back, small: true);
            Press(back); await Task.Delay(180);
            while (vm.Home.GameItems.Count > 0) vm.Home.RemoveSelectedGameCommand.Execute(default);
            vm.Home.Tap.Value = vm.Home.Gestures.Value = vm.Home.Battery.Value = false;
            await Task.Delay(230); Shot(main, "empty");
            Check(vm.Home.SelectedGame.Value == null && !Find<ListBoxItem>(main).Any(), "empty library");
            Check(!Find<SettingsCard>(main).Any(c => c.IsVisible), "empty library hides the launch card");
            vm.Home.AddBunchGamesCommand.Execute([Self, Self, "unknown.txt"]);
            await Task.Delay(250); Shot(main, "one");
            Check(vm.Home.GameItems.Count == 1 && vm.Home.SelectedGame.Value?.Path == Self, "add games and skip duplicates");
        }
    }

    private async Task About(FrameworkElement main, Button back, bool small)
    {
        static void Invoke(Button button)
        {
            var peer = UIElementAutomationPeer.CreatePeerForElement(button);
            ((IInvokeProvider)peer.GetPattern(PatternInterface.Invoke)).Invoke();
        }

        var settings = Find<SettingsPage>(main).Single();
        var model = (SettingsPageViewModel)settings.DataContext;
        var list = (ScrollViewer)settings.FindName("SettingsList");
        var card = (SettingsCard)settings.FindName("AboutCard");
        var link = (Button)settings.FindName("SettingsLink");
        var advanced = (SettingsExpander)settings.FindName("LauncherOptions");
        var expanded = advanced.IsExpanded;
        if (!small)
        {
            var options = (SettingsExpander)settings.FindName("TouchOptions");
            options.IsExpanded = true;
            await Task.Delay(260);
            list.ScrollToBottom();
            await Task.Delay(220);
            var editor = Find<MenuEditor>(options).Single();
            var buttons = Find<MenuPreview>(editor).ToArray();
            Check(buttons.Length == 6 && buttons.All(b => b.DataContext is MenuSlot && b.IsVisible),
                "editor uses live menu items");
            Shot(main, "menu-editor");
            model.Dot.Add.Execute(default);
            await Task.Delay(60);
            Check(Find<MenuPreview>(editor).Count() == 7, "add icon updates editor");
            model.Dot.Reset.Execute(default);
            options.IsExpanded = false;
            list.ScrollToTop();
            await Task.Delay(250);
        }
        if (small)
        {
            list.ScrollToBottom();
            await Task.Delay(250);
            Shot(main, "small-about-card");
        }
        var offset = list.VerticalOffset;
        Check(card.IsClickEnabled && card.IsVisible && !link.IsVisible &&
            Find<TextBlock>(card).Any(t => t.Text == model.About.Version) && !Find<AboutPage>(main).Any(x => x.IsVisible),
            "settings shows a clickable About card with the version");
        Invoke(card);
        await Task.Delay(270);
        Shot(main, small ? "small-about" : "about");
        var details = Find<AboutPage>(main).Single();
        Check(details.IsVisible && !list.IsVisible && link.IsVisible && Equals(link.Content, Strings.SettingsTitle) &&
            ((TextBlock)settings.FindName("Heading")).Text == Strings.MainNavAbout,
            "About opens with a Settings breadcrumb");
        Check(AutomationProperties.GetName(back) == Strings.BackToSettings && Equals(back.ToolTip, Strings.BackToSettings),
            "title bar announces the parent page");
        Check(Find<SettingsCard>(details).Any(c => c.IsVisible && c.IsClickEnabled && c.Command == model.About.OpenSourceCommand) &&
            Find<TextBlock>(details).Any(t => t.IsVisible && t.Text == Strings.AboutLicenseNotice) &&
            ((Button)details.FindName("CopyButton")).IsVisible == model.About.ShowQqGroup,
            "About shows project, license and regional contact options");
        Invoke(small ? back : link);
        await Task.Delay(260);
        Check(list.IsVisible && !details.IsVisible && settings.DataContext == model && Equals(back.ToolTip, Strings.Back) &&
            Math.Abs(list.VerticalOffset - offset) < 1 && advanced.IsExpanded == expanded,
            small ? "title bar restores scrolled settings" : "breadcrumb restores settings");
    }
}
