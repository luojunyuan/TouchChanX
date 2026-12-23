using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using R3;
using TouchChan.Models;
using TouchChan.Services;
using TouchChan.ViewModels;
using TouchChan.Views;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;
using static Windows.Win32.UI.WindowsAndMessaging.SYSTEM_METRICS_INDEX;

namespace TouchChan;

public partial class MainWindow : Window
{
    private readonly MainWindowViewModel _model;
    private readonly SettingsAutosave _autosave;
    private readonly UserDialogs _dialogs;
    private readonly CancellationTokenSource _lifetime = new();
    private DisposableBag _subscriptions;
    private GameWorkspace? _games;

    public MainWindow() : this(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TouchChan", "settings.json"))
    {
    }

    internal MainWindow(string settingsFile)
    {
        _dialogs = new(this);
        _model = new(AppSettings.Load(settingsFile), _dialogs, Launch);
        _autosave = new(settingsFile, _model.Changes, _model.GetSettings,
            new DispatcherSynchronizationContext(Dispatcher), ShowSaveError);
        DataContext = _model;
        InitializeComponent();

        var back = this.Event().PreviewKeyDown
            .Where(e => _model.CanGoBack.Value &&
                (e.Key == Key.Escape || (e.SystemKey == Key.Left && Keyboard.Modifiers == ModifierKeys.Alt)))
            .Do(e => e.Handled = true)
            .AsUnitObservable();
        AppTitleBar.Event().BackRequested.Merge(back)
            .Subscribe(_ => _model.Back()).AddTo(ref _subscriptions);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var source = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
        var games = new GameWorkspace(source, _model.Home.Tools, _model.Dot.Options, _model.Dock);
        _games = games;
        games.Customize.Subscribe(_ =>
        {
            _model.CustomizeDot();
            Reveal();
        }).AddTo(ref _subscriptions);
        var events = this.Event();
        var selection = events.Presented.Select(visible =>
            visible ? _model.ActivityPath : Observable.Return<string?>(null)).Switch();

        games.ObserveActivity(selection, events.Activated)
            .Subscribe(state => _model.Home.Activity.Value = state).AddTo(ref _subscriptions);
        games.SessionsChanged.Where(_ => !games.HasGames && !IsVisible && !_model.Home.Busy.Value)
            .Subscribe(_ => Close()).AddTo(ref _subscriptions);
        games.InputErrors.SubscribeAwait(async (error, _) =>
        {
            Debug.WriteLine(error);
            await _dialogs.ShowMessageAsync(Strings.Tools, Strings.InputError);
        }, AwaitOperation.Drop).AddTo(ref _subscriptions);
    }

    protected override void OnContentRendered(EventArgs e)
    {
        base.OnContentRendered(e);
        // Avaron's default template uses an English tooltip and automation name.
        if (AppTitleBar.Template?.FindName("PART_Back", AppTitleBar) is Button back)
        {
            var label = new Binding("BackLabel.Value") { Source = _model };
            back.SetBinding(ToolTipProperty, label);
            back.SetBinding(AutomationProperties.NameProperty, label);
        }
    }

    internal void Reveal()
    {
        if (_lifetime.IsCancellationRequested) return;
        if (!IsVisible) Show();
        if (WindowState == WindowState.Minimized)
            PInvoke.ShowWindow(new HWND(new WindowInteropHelper(this).Handle), SHOW_WINDOW_CMD.SW_RESTORE);
        if (Activate() || Topmost) return;

        // Windows can deny keyboard focus. Still raise the window once, leaving it unpinned.
        SetCurrentValue(TopmostProperty, true);
        SetCurrentValue(TopmostProperty, false);
    }

    internal async ValueTask OpenGameAsync(string path, CancellationToken token)
    {
        // A command-line launch may arrive while the user is launching from the library.
        await _model.Home.Busy.FirstAsync(busy => !busy, token);
        if (GamePath.Resolve(path) is not { } game ||
            StringComparer.OrdinalIgnoreCase.Equals(game.Path, Environment.ProcessPath))
        {
            Reveal();
            await Dispatcher.Yield(DispatcherPriority.Loaded);
            await _dialogs.ShowMessageAsync(Strings.HomeLaunchFailedTitle, $"{Strings.GameArgumentHint}\n{path}");
            return;
        }
        await _model.LaunchGameAsync(game);
    }

    internal async Task Launch(LaunchRequest request)
    {
        var games = _games ?? throw new InvalidOperationException(Strings.NoGameWindow);
        try
        {
            if (await games.LaunchAsync(request, _lifetime.Token) is { } started)
                _model.Home.RecordPlay(request.Path, started);
        }
        catch
        {
            if (!IsVisible)
            {
                Reveal();
                await Dispatcher.Yield(DispatcherPriority.Loaded);
            }
            throw;
        }
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        if ((_games is { HasGames: true } || _model.Home.Busy.Value) && !Dispatcher.HasShutdownStarted)
        {
            e.Cancel = true;
            Hide();
            _autosave.Flush();
        }
        base.OnClosing(e);
    }

    protected override void OnStateChanged(EventArgs e)
    {
        base.OnStateChanged(e);
        UpdateFrameInsets(VisualTreeHelper.GetDpi(this));
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        UpdateFrameInsets(newDpi);
    }

    private void UpdateFrameInsets(DpiScale dpi)
    {
        // Maximized WindowChrome extends the resize frame beyond the monitor's work area.
        if (WindowState != WindowState.Maximized)
        {
            LayoutRoot.Margin = default;
            return;
        }

        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 14393)) return;
        var scale = (uint)Math.Round(dpi.PixelsPerInchX);
        var padding = PInvoke.GetSystemMetricsForDpi(SM_CXPADDEDBORDER, scale);
        var x = (PInvoke.GetSystemMetricsForDpi(SM_CXSIZEFRAME, scale) + padding) / dpi.DpiScaleX;
        var y = (PInvoke.GetSystemMetricsForDpi(SM_CYSIZEFRAME, scale) + padding) / dpi.DpiScaleY;
        LayoutRoot.Margin = new Thickness(x, y, x, y);
    }

    private void ShowSaveError(Exception error) =>
        MessageBox.Show($"{Strings.SaveFailed}\n{error.Message}", Title, MessageBoxButton.OK, MessageBoxImage.Warning);

    protected override void OnClosed(EventArgs e)
    {
        _lifetime.Cancel();
        _subscriptions.Dispose();
        _games?.Dispose();
        _autosave.Dispose();
        _model.Dispose();
        _lifetime.Dispose();
        base.OnClosed(e);
    }
}
