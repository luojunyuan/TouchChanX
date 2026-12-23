using System.Windows;
using System.Windows.Media;
using TouchChan.Overlays;

namespace TouchChan.Views;

/// <summary>The settings preview uses the same artwork as the game overlay.</summary>
public sealed class TouchGlyph : FrameworkElement
{
    public static readonly DependencyProperty LegacyProperty = DependencyProperty.Register(
        nameof(Legacy), typeof(bool), typeof(TouchGlyph),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public bool Legacy
    {
        get => (bool)GetValue(LegacyProperty);
        set => SetValue(LegacyProperty, value);
    }

    private readonly BallVisual _ball = new();

    public TouchGlyph() => AddVisualChild(_ball);

    protected override int VisualChildrenCount => 1;
    protected override Visual GetVisualChild(int index) => index == 0 ? _ball : throw new ArgumentOutOfRangeException(nameof(index));
    protected override void OnRender(DrawingContext drawingContext)
    {
        double side = Math.Min(RenderSize.Width, RenderSize.Height);
        if (side > 0) _ball.Update(new Rect(0, 0, side, side), new(Legacy), 0);
    }
}
