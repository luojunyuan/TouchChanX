using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using R3;
using TouchChan.Services;
using TouchChan.Views;
using Windows.Win32;
using Windows.Win32.UI.WindowsAndMessaging;

namespace TouchChan.Overlays;

/// <summary>Cover the game frame. The player can choose whether to pause the game underneath.</summary>
internal sealed partial class LockWindow : OverlayWindow
{
    private readonly nint _game;
    private readonly uint _pid;
    private readonly Action _closed;
    private readonly IDisposable _subscriptions;
    private GameSuspension? _suspension;

    internal bool Frozen => _suspension != null;

    internal LockWindow(nint game, uint pid, Action closed) : base(game, OverlayKind.Lock)
    {
        _game = game;
        _pid = pid;
        _closed = closed;
        InitializeComponent();

        var events = this.Event();
        _subscriptions = Disposable.Combine(
            events.Routed<SizeChangedEventArgs>(SizeChangedEvent)
                .Select(e => e.NewSize.Width < 544 && e.NewSize.Height > e.NewSize.Width * 0.7
                    ? Orientation.Vertical : Orientation.Horizontal)
                .DistinctUntilChanged().Subscribe(direction => Actions.Orientation = direction),
            FreezeButton.Event().Click.Subscribe(_ => Freeze()),
            UnlockButton.Event().Click.Subscribe(_ => Unlock()),
            CancelButton.Event().Click.AsUnitObservable()
                .Merge(events.PreviewKeyDown.Where(e => e.Key == Key.Escape).Do(e => e.Handled = true).AsUnitObservable())
                .Subscribe(_ => Close()));
    }

    private void Freeze()
    {
        if (Frozen || Destroyed) return;
        // Windows shares an input queue between an owned window and its owner.
        // Break that link before pausing the game, or the unlock button can hang with it.
        if (SetGameOwner(0)) _suspension = GameSuspension.TryFreeze(_game, _pid);
        ErrorMessage.Visibility = Frozen ? Visibility.Collapsed : Visibility.Visible;
        if (!Frozen)
        {
            RestoreOwner();
            return;
        }
        UpdateButtons();
    }

    private void Unlock()
    {
        ResumeGame();
        RestoreOwner();
        if (!Destroyed) UpdateButtons();
    }

    private void UpdateButtons()
    {
        FreezeButton.IsEnabled = !Frozen;
        UnlockButton.IsEnabled = Frozen;
        (Frozen ? UnlockButton : FreezeButton).Focus();
    }

    private void RestoreOwner()
    {
        if (WindowsApi.ProcessId(_game) != _pid || !SetGameOwner(_game)) Close();
    }

    private bool SetGameOwner(nint owner)
    {
        try
        {
            new WindowInteropHelper(this).Owner = owner;
            return (nint)PInvoke.GetWindow(Handle, GET_WINDOW_CMD.GW_OWNER) == owner;
        }
        catch (Win32Exception ex)
        {
            Debug.WriteLine(ex);
            return false;
        }
    }

    private void ResumeGame()
    {
        _suspension?.Dispose();
        _suspension = null;
    }

    protected override void OnClosed(EventArgs e)
    {
        ResumeGame();
        _subscriptions.Dispose();
        base.OnClosed(e);
        _closed();
    }
}
