using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using Avaron.UI.Xaml.Controls;
using R3;
using Windows.Win32;

namespace TouchChan.Views;

internal static class ControlEvents
{
    public static WindowEvents Event(this Window window) => new(window);
    public static SourceEvents Event(this HwndSource source) => new(source);
    public static DialogEvents Event(this ContentDialog dialog) => new(dialog);
    public static TitleBarEvents Event(this TitleBar titleBar) => new(titleBar);
    public static ElementEvents Event(this FrameworkElement element) => new(element);

    internal class ElementEvents(FrameworkElement element)
    {
        // WPF permits a RoutedEventHandler on any routed event, including direct and preview events.
        public Observable<T> Routed<T>(RoutedEvent id) where T : RoutedEventArgs =>
            Observable.FromEvent<RoutedEventHandler, T>(
                emit => (_, args) => emit((T)args),
                h => element.AddHandler(id, h), h => element.RemoveHandler(id, h));

        public Observable<RoutedEventArgs> Click => Routed<RoutedEventArgs>(ButtonBase.ClickEvent);

        public Observable<KeyEventArgs> PreviewKeyDown => Routed<KeyEventArgs>(Keyboard.PreviewKeyDownEvent);

        public Observable<object?> DataContextChanged =>
            Observable.FromEvent<DependencyPropertyChangedEventHandler, object?>(
                emit => (_, args) => emit(args.NewValue),
                h => element.DataContextChanged += h, h => element.DataContextChanged -= h);

        public Observable<bool> VisibilityChanged =>
            Observable.FromEvent<DependencyPropertyChangedEventHandler, bool>(
                emit => (_, args) => emit((bool)args.NewValue),
                h => element.IsVisibleChanged += h, h => element.IsVisibleChanged -= h);
    }

    internal readonly struct TitleBarEvents(TitleBar titleBar)
    {
        public Observable<Unit> BackRequested { get; } = Observable.FromEventHandler(
            handler => titleBar.BackRequested += handler, handler => titleBar.BackRequested -= handler).AsUnitObservable();
    }

    internal sealed class WindowEvents(Window window) : ElementEvents(window)
    {
        public Observable<Unit> Activated => Observable.FromEventHandler(
            h => window.Activated += h, h => window.Activated -= h).AsUnitObservable();

        public Observable<bool> Presented => VisibilityChanged.AsUnitObservable()
            .Merge(Observable.FromEventHandler(h => window.StateChanged += h, h => window.StateChanged -= h)
                .AsUnitObservable())
            .Prepend(Unit.Default)
            .Select(_ => window.IsVisible && window.WindowState != WindowState.Minimized)
            .DistinctUntilChanged();
    }

    internal sealed class SourceEvents(HwndSource source)
    {
        public Observable<Unit> DisplayChanged => Observable.Create<Unit>(observer =>
        {
            nint OnMessage(nint hwnd, int message, nint wp, nint lp, ref bool handled)
            {
                if (message is (int)PInvoke.WM_MOVE or (int)PInvoke.WM_DISPLAYCHANGE)
                    observer.OnNext(Unit.Default);
                return 0;
            }
            source.AddHook(OnMessage);
            return Disposable.Create(() =>
            {
                if (!source.IsDisposed) source.RemoveHook(OnMessage);
            });
        });
    }

    internal readonly struct DialogEvents(ContentDialog dialog)
    {
        public Observable<Unit> Opened { get; } = Observable.FromEventHandler<ContentDialogOpenedEventArgs>(
            handler => dialog.Opened += handler, handler => dialog.Opened -= handler).AsUnitObservable();
    }
}
