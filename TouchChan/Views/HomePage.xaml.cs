using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using R3;
using ToggleSwitch = Avaron.UI.Xaml.Controls.ToggleSwitch;
using TouchChan.ViewModels;

namespace TouchChan.Views;

public partial class HomePage : UserControl
{
    public HomePage()
    {
        InitializeComponent();
        var events = this.Event();
        events.Routed<SizeChangedEventArgs>(SizeChangedEvent)
            .Select(e => e.NewSize.Width < 620 ? Visibility.Collapsed : Visibility.Visible)
            .DistinctUntilChanged()
            .Subscribe(visibility => AddLabel.Visibility = visibility);

        var keys = events.PreviewKeyDown;
        BindGameList(keys);
        BindFlyouts(keys);
        BindFileDrop(events);
    }

    private void BindGameList(Observable<KeyEventArgs> keys)
    {
        var list = GameList.Event();
        list.Routed<SelectionChangedEventArgs>(Selector.SelectionChangedEvent)
            .Select(_ => GameList.SelectedItem).Where(item => item != null)
            .Subscribe(GameList.ScrollIntoView);

        var doubleClick = list.Routed<MouseButtonEventArgs>(MouseDoubleClickEvent)
            .Where(e => e.ChangedButton == MouseButton.Left && e.OriginalSource is DependencyObject source &&
                ItemsControl.ContainerFromElement(GameList, source) is ListBoxItem { IsSelected: true });
        var enter = keys.Where(e => e.Key == Key.Enter && GameList.IsKeyboardFocusWithin);
        doubleClick.Select(e => (RoutedEventArgs)e).Merge(enter.Select(e => (RoutedEventArgs)e))
            .Subscribe(e =>
            {
                if (DataContext is not HomePageViewModel { Busy.Value: false } home) return;
                e.Handled = true;
                home.LaunchSelectedGameCommand.Execute(default);
            });
    }

    private void BindFlyouts(Observable<KeyEventArgs> keys)
    {
        foreach (var label in new[] { TapLabel, GesturesLabel, BatteryLabel })
            label.Event().Routed<MouseButtonEventArgs>(MouseLeftButtonUpEvent).Subscribe(_ =>
            {
                if (label.Target is ToggleSwitch toggle)
                    toggle.SetCurrentValue(ToggleSwitch.IsOnProperty, !toggle.IsOn);
            });

        var layer = DismissLayer.Event();
        var outside = layer.Routed<MouseButtonEventArgs>(MouseLeftButtonDownEvent)
            .Where(e => e.OriginalSource == DismissLayer);
        var action = layer.Click.Where(e => e.OriginalSource is Button);
        var escape = keys.Where(e => e.Key == Key.Escape).Do(e => e.Handled = true);
        var dismiss = Observable.Merge(outside.AsUnitObservable(), action.AsUnitObservable(), escape.AsUnitObservable());

        void Bind(Button button, Border panel)
        {
            button.Event().Click
                .Do(_ =>
                {
                    DismissLayer.Visibility = panel.Visibility = Visibility.Visible;
                    Library.IsHitTestVisible = false;
                    panel.Focus();
                })
                .Select(_ => dismiss.Take(1))
                .Switch()
                .Subscribe(_ =>
                {
                    DismissLayer.Visibility = panel.Visibility = Visibility.Collapsed;
                    Library.IsHitTestVisible = true;
                    button.Focus();
                });
        }

        Bind(ToolsButton, ToolsPanel);
        Bind(OptionsButton, OptionsPanel);
        Bind(ManageButton, ManagePanel);
    }

    private void BindFileDrop(ControlEvents.ElementEvents events)
    {
        static bool CanCopy(DragEventArgs e) =>
            e.AllowedEffects.HasFlag(DragDropEffects.Copy) && e.Data.GetDataPresent(DataFormats.FileDrop);

        events.Routed<DragEventArgs>(DragDrop.PreviewDragOverEvent).Subscribe(e =>
        {
            e.Effects = CanCopy(e) ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
            DropCaption.Visibility = e.Effects == DragDropEffects.Copy ? Visibility.Visible : Visibility.Collapsed;
        });
        events.Routed<DragEventArgs>(DragDrop.PreviewDragLeaveEvent)
            .Subscribe(_ => DropCaption.Visibility = Visibility.Collapsed);
        events.Routed<DragEventArgs>(DragDrop.PreviewDropEvent).Subscribe(e =>
        {
            DropCaption.Visibility = Visibility.Collapsed;
            e.Handled = true;
            e.Effects = DragDropEffects.None;
            if (!CanCopy(e) || DataContext is not HomePageViewModel home ||
                e.Data.GetData(DataFormats.FileDrop) is not string[] paths) return;
            home.AddBunchGamesCommand.Execute(paths);
            e.Effects = DragDropEffects.Copy;
        });
    }
}

public sealed class InvertBoolean : IValueConverter
{
    public object Convert(object value, Type type, object parameter, System.Globalization.CultureInfo culture) => value is false;
    public object ConvertBack(object value, Type type, object parameter, System.Globalization.CultureInfo culture) => value is false;
}
