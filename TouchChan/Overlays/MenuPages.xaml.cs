using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using TouchChan.Models;

namespace TouchChan.Overlays;

/// <summary>Keep the outgoing page alive while the next page expands from the selected cell.</summary>
internal sealed partial class MenuPages : Grid
{
    private static readonly SolidColorBrush Pressed = new(Color.FromRgb(0xA8, 0xDC, 0xF6));
    private const int PageDuration = 200;
    private ItemsControl _current, _previous;
    private TouchMenu? _menu;
    private Border? _highlighted;

    public MenuPages()
    {
        InitializeComponent();
        (_current, _previous) = (First, Second);
    }

    public void Highlight(Border? item)
    {
        if (_highlighted == item) return;
        _highlighted?.ClearValue(TextElement.ForegroundProperty);
        _highlighted = item;
        item?.SetValue(TextElement.ForegroundProperty, Pressed);
    }

    public void Show(MenuPage page)
    {
        if (_menu?.Page == page) return;
        var next = TouchMenu.For(page);
        bool first = _menu == null;
        bool back = _menu?.Parent == page;
        Highlight(null);
        (_current, _previous) = (_previous, _current);
        _previous.IsHitTestVisible = false;
        _current.IsHitTestVisible = true;
        _current.ItemsSource = next.Items;
        _current.UpdateLayout();

        if (back) Spread(_previous, _menu!.Origin, reverse: true);
        else Spread(_current, first ? Cell.Center : next.Origin, reverse: false);

        Motion.To(_previous, OpacityProperty, 0, first ? 0 : back ? 115 : 160);
        Motion.To(_current, OpacityProperty, 1, back ? 135 : PageDuration, from: 0, delay: back ? 95 : 0);
        _menu = next;
    }

    public void Reset()
    {
        Highlight(null);
        _menu = null;
        First.ItemsSource = Second.ItemsSource = null;
    }

    private static void Spread(ItemsControl host, Cell origin, bool reverse)
    {
        if (!SystemParameters.ClientAreaAnimation) return;
        foreach (MenuItemModel item in host.Items)
        {
            if (host.ItemContainerGenerator.ContainerFromItem(item) is not UIElement presenter) continue;
            var offset = new TranslateTransform();
            presenter.RenderTransform = offset;
            var dx = ((int)origin % 3 - item.Column) * host.ActualWidth / 3;
            var dy = ((int)origin / 3 - item.Row) * host.ActualHeight / 3;
            Motion.To(offset, TranslateTransform.XProperty, reverse ? dx : 0, PageDuration, reverse ? 0 : dx);
            Motion.To(offset, TranslateTransform.YProperty, reverse ? dy : 0, PageDuration, reverse ? 0 : dy);
        }
    }
}
