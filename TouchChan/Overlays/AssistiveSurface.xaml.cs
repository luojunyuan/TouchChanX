using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using R3;
using TouchChan.Models;
using TouchChan.ViewModels;
using TouchChan.Views;

namespace TouchChan.Overlays;

internal sealed partial class AssistiveSurface : Canvas
{
    private const double Size = AssistiveLayout.MenuSize;

    public AssistiveSurface()
    {
        InitializeComponent();
        Surface.Width = Surface.Height = Size;
        SetLeft(Surface, -Size / 2);
        SetTop(Surface, -Size / 2);
    }

    public (bool Inside, MenuTarget? Target) Track(PointerFrame pointer)
    {
        var hit = InputHitTest(pointer.Position);
        var button = hit as Border;
        Pages.Highlight(pointer.IsFinal ? null : button);
        return (hit != null && hit != this, button?.Tag as MenuTarget?);
    }

    public Observable<Unit> Show(AssistiveState state, AssistiveLayout layout, bool legacy)
    {
        int ms = state.Mode switch
        {
            AssistiveMode.Opening => 400,
            AssistiveMode.Closing => 250,
            AssistiveMode.Docking => 200,
            _ => 0
        };
        var side = state.IsMenu ? layout.Menu : layout.Dot;
        var x = state.Position.X + side / 2;
        var y = state.Position.Y + side / 2;
        if (state.Mode == AssistiveMode.Dragging)
        {
            Center.X = x;
            Center.Y = y;
            return Observable.Empty<Unit>();
        }

        var idle = state.Mode == AssistiveMode.Idle;
        if (idle) Motion.To(Surface, OpacityProperty, .4, 400, from: 1, delay: 4000);
        else if (state.Mode == AssistiveMode.Pressed) Motion.To(Surface, OpacityProperty, 1, 100);
        else Motion.To(Surface, OpacityProperty, 1, 0);

        ButtonScale.ScaleX = ButtonScale.ScaleY = layout.Dot / TouchGlyph.Diameter;
        Pages.Visibility = state.IsMenu || state.Mode == AssistiveMode.Closing ? Visibility.Visible : Visibility.Collapsed;
        if (state.IsMenu) Pages.Show(state.Page);
        else if (idle) Pages.Reset();

        double radius = state.IsMenu ? 38 : Size * AssistiveLayout.CornerRatio(legacy);
        Motion.To(Plate, Rectangle.RadiusXProperty, radius, ms);
        Motion.To(Plate, Rectangle.RadiusYProperty, radius, ms);
        Motion.To(Scale, ScaleTransform.ScaleXProperty, side / Size, ms);
        Motion.To(Scale, ScaleTransform.ScaleYProperty, side / Size, ms);
        Motion.To(Center, TranslateTransform.XProperty, x, ms);
        var movement = Motion.To(Center, TranslateTransform.YProperty, y, ms);
        Motion.To(Pages, OpacityProperty, state.IsMenu ? 1 : 0, ms);
        Motion.To(Button, OpacityProperty, state.IsMenu ? 0 : 1, Math.Min(180, ms));

        if (ms == 0) return Observable.Empty<Unit>();
        return movement?.Event().Completed ?? Observable.Return(Unit.Default);
    }
}
