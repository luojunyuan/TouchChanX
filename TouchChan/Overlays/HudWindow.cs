using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using R3;
using TouchChan.Input;
using TouchChan.Models;
using TouchChan.Services;
using TouchChan.ViewModels;
using TouchChan.Views;
using Rect = System.Drawing.Rectangle;

namespace TouchChan.Overlays;

/// <summary>One click-through monitor surface. Only the dimmer follows the game client.</summary>
internal sealed class HudWindow : OverlayWindow
{
    private readonly Border _shade = new()
    {
        HorizontalAlignment = HorizontalAlignment.Left,
        VerticalAlignment = VerticalAlignment.Top,
        Background = Brushes.Black,
        Visibility = Visibility.Collapsed
    };
    private readonly BatteryPanel _battery = new()
    {
        HorizontalAlignment = HorizontalAlignment.Right,
        VerticalAlignment = VerticalAlignment.Top,
        Margin = new(0, 12, 12, 0),
        Visibility = Visibility.Collapsed
    };
    private readonly GestureToast _toast = new()
    {
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Top,
        Margin = new(0, 20, 0, 0)
    };
    private readonly Subject<TouchAction> _gestures = new();
    private readonly IDisposable _subscriptions;
    internal bool Animating => _toast.Active;

    public HudWindow() : base(0, OverlayKind.Hud)
    {
        Title = Strings.Tools;
        Content = new Grid { IsHitTestVisible = false, Children = { _shade, _battery, _toast } };

        var ui = new DispatcherSynchronizationContext(Dispatcher);
        _subscriptions = Disposable.Combine(
            _toast.Listen(_gestures).Subscribe(_ =>
            {
                if (IsVisible && !_battery.IsVisible && !_shade.IsVisible) Hide();
            }),
            _battery.Event().VisibilityChanged
                .DistinctUntilChanged()
                .Select(visible => visible
                    ? BatteryMonitor.Observe().ObserveOn(ui)
                    : Observable.Empty<BatteryReading>())
                .Switch()
                .Subscribe(reading => _battery.DataContext = new BatteryViewModel(reading)));
    }

    internal void Gesture(TouchAction action)
    {
        if (action != TouchAction.Tap) _gestures.OnNext(action);
    }

    internal void Update(Rect monitor, Rect client, bool battery, int shade)
    {
        _battery.Visibility = battery ? Visibility.Visible : Visibility.Collapsed;
        if (!battery && !Animating && shade == 0)
        {
            if (IsVisible) Hide();
            return;
        }

        Place(monitor);
        var dpi = VisualTreeHelper.GetDpi(this);
        if (Animating)
        {
            var card = battery ? _battery.RenderSize : default;
            _toast.Margin = ToastMargin(monitor.Width / dpi.DpiScaleX, card, Math.Max(_toast.MinWidth, _toast.ActualWidth));
        }
        _shade.Visibility = shade > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (shade == 0) return;
        _shade.Opacity = shade * 0.10;
        _shade.Width = client.Width / dpi.DpiScaleX;
        _shade.Height = client.Height / dpi.DpiScaleY;
        _shade.Margin = new((client.Left - monitor.Left) / dpi.DpiScaleX, (client.Top - monitor.Top) / dpi.DpiScaleY, 0, 0);
    }

    // Keep the toast centered unless the battery card occupies that space in portrait orientation.
    internal static Thickness ToastMargin(double width, Size card, double toastWidth)
    {
        const double gap = 12;
        double available = width - card.Width - 2 * gap;
        if (card.Width == 0 || available >= (width + toastWidth) / 2) return new(0, 20, 0, 0);
        if (available >= toastWidth + gap) return new(0, 20, width + toastWidth - 2 * available, 0);
        return new(0, card.Height + 2 * gap, 0, 0);
    }

    protected override void OnClosed(EventArgs e)
    {
        _subscriptions.Dispose();
        _gestures.Dispose();
        base.OnClosed(e);
    }
}
