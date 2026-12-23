using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using R3;
using TouchChan.Overlays;
using TouchChan.ViewModels;

namespace TouchChan.Views;

public partial class MenuEditor : UserControl
{
    internal ContextMenu? Picker { get; private set; }

    public MenuEditor()
    {
        InitializeComponent();
        Icons.Event().Click.Subscribe(e =>
        {
            if (e.OriginalSource is not Button { DataContext: MenuSlot slot } button) return;
            var menu = Picker = new ContextMenu
            {
                PlacementTarget = button,
                Placement = PlacementMode.Bottom,
                MaxHeight = Math.Min(520, SystemParameters.WorkArea.Height * .72)
            };
            menu.Event().Routed<RoutedEventArgs>(ContextMenu.ClosedEvent).Take(1).Subscribe(_ => Picker = null);
            foreach (var choice in MenuSlot.Choices)
                menu.Items.Add(new MenuItem
                {
                    Header = choice.Label,
                    IsChecked = slot.Item.Target.Equals(choice.Target),
                    Command = slot.Assign,
                    CommandParameter = choice,
                    MinHeight = 36
                });
            menu.IsOpen = true;
        });
    }
}

public sealed class MenuPreview : FrameworkElement
{
    public MenuPreview() => this.Event().DataContextChanged.Subscribe(_ => InvalidateVisual());

    protected override void OnRender(DrawingContext drawingContext)
    {
        if (DataContext is not MenuSlot slot) return;
        drawingContext.PushTransform(new TranslateTransform(53, 38));
        drawingContext.DrawDrawing(Artwork.ItemDrawing(slot.Item, false));
        drawingContext.Pop();
    }
}
