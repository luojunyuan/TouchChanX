using TouchChan.Models;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace TouchChan.Views;

// The floating button and its settings preview share the same three rings.
public sealed class TouchGlyph : Viewbox
{
    public const double Diameter = AssistiveLayout.DotDiameter;

    public TouchGlyph()
    {
        Child = new Grid
        {
            Width = Diameter,
            Height = Diameter,
            Children =
            {
                Ring(2, 0x50, 0x23),
                Ring(3, 0x93, 0x43),
                Ring(4, 0xFF, 0x68)
            }
        };
    }

    private static Ellipse Ring(int margin, byte fill, byte stroke) => new()
    {
        Fill = new SolidColorBrush(Color.FromRgb(fill, fill, fill)),
        Stroke = new SolidColorBrush(Color.FromRgb(stroke, stroke, stroke)),
        StrokeThickness = 1,
        Margin = new(Diameter * margin / 16)
    };
}
