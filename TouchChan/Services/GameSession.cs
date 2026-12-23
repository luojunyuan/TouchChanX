using System.ComponentModel;
using System.Diagnostics;
using System.Windows.Threading;
using R3;
using TouchChan.Models;
using TouchChan.Overlays;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Accessibility;
using static TouchChan.Services.WindowsApi;

namespace TouchChan.Services;

/// <summary>One game window with either the client-area dot or a full-window lock.</summary>
internal sealed class GameSession : IDisposable
{
    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    private readonly WINEVENTPROC _location;
    private readonly Action<DockPosition> _save;
    private readonly Action _refreshHud, _customize;
    private OverlayWindow? _overlay;
    private DockPosition _anchor;
    private AssistiveOptions _assistive;
    private GameCommands? _commands;
    private ReactiveCommand<MenuAction>? _execute;
    private HWND _target;
    private HWINEVENTHOOK _hook;
    private uint _pid;
    private int _missing;
    private bool _disposed, _queued;

    internal GameSession(string path, DockPosition anchor, AssistiveOptions assistive, Action<DockPosition> save,
        Action refreshHud, Action customize)
    {
        Path = path;
        _anchor = anchor;
        _assistive = assistive;
        _save = save;
        _refreshHud = refreshHud;
        _customize = customize;
        _location = LocationChanged;
    }

    internal string Path { get; }
    internal nint Window => Valid && (Frozen || PInvoke.IsWindowVisible(_target)) ? (nint)_target : 0;
    internal bool Owns(nint window) => window == _target && Window != 0;
    internal int Shade => _commands?.Shade ?? 0;
    internal bool BlocksGame => _overlay is not AssistiveWindow { BlocksGame: false, IsVisible: true, Destroyed: false };

    private bool Frozen => _overlay is LockWindow { Frozen: true };
    private bool Valid => !_disposed && !_target.IsNull && ProcessId(_target) == _pid;

    internal DateTimeOffset StartedAt()
    {
        try
        {
            using var process = Process.GetProcessById((int)_pid);
            return process.StartTime.ToUniversalTime();
        }
        catch (Exception e) when (e is ArgumentException or Win32Exception or InvalidOperationException)
        {
            // Some elevated games allow window discovery but deny process queries.
            return DateTimeOffset.UtcNow;
        }
    }

    internal void SetAssistive(AssistiveOptions value)
    {
        _assistive = value;
        if (_overlay is AssistiveWindow dot) dot.SetAssistive(value);
    }

    internal void Attach(nint target)
    {
        Detach();
        _target = new(target);
        _pid = ProcessId(target);
        if (_pid == 0) throw new InvalidOperationException(Strings.NoGameWindow);
        var commands = _commands = new(target, _refreshHud, OpenLock, level =>
        {
            if (_target == target && _overlay is AssistiveWindow { Destroyed: false } dot) dot.VolumeChanged(level);
        });
        _execute = new ReactiveCommand<MenuAction>((action, _) =>
            Valid ? commands.ExecuteAsync(action) : ValueTask.CompletedTask, awaitOperation: AwaitOperation.Drop);
        _hook = PInvoke.SetWinEventHook(PInvoke.EVENT_OBJECT_LOCATIONCHANGE, PInvoke.EVENT_OBJECT_LOCATIONCHANGE,
            default(HMODULE), _location, _pid, 0, PInvoke.WINEVENT_OUTOFCONTEXT);
        _missing = 0;
        ShowDot();
    }

    private void ShowDot()
    {
        if (_execute == null) return;
        _overlay = new AssistiveWindow(_target, _anchor, _assistive, SaveDock, _execute.Execute, _customize);
        Position();
    }

    private void OpenLock()
    {
        if (_overlay is not AssistiveWindow dot || !TryBounds(_target, out var bounds)) return;
        var cover = new LockWindow(_target, _pid, LockClosed);
        try { cover.Place(bounds); }
        catch (Win32Exception ex)
        {
            // The target may have closed between reading its bounds and assigning the owner.
            Debug.WriteLine(ex);
            if (!cover.Destroyed) cover.Close();
            return;
        }

        if (cover.Destroyed) return;
        _overlay = cover;
        // Even a hidden owned dot would keep our input queue attached to the game.
        dot.Close();
        cover.Activate();
    }

    private void LockClosed()
    {
        if (_overlay is not LockWindow || !Valid || _dispatcher.HasShutdownStarted) return;
        ShowDot();
        Activate(_target);
    }

    internal void ReturnToGame()
    {
        if (!Frozen) Activate(_target);
        if (_overlay is LockWindow cover)
        {
            Position();
            cover.Activate();
        }
    }

    private void LocationChanged(HWINEVENTHOOK hook, uint evt, HWND hwnd, int obj, int child, uint thread, uint time)
    {
        if (_disposed || hwnd != _target || obj != 0 || _queued) return;
        _queued = true;
        _dispatcher.BeginInvoke(() =>
        {
            _queued = false;
            if (!Valid) return;
            Position();
            _refreshHud();
        }, DispatcherPriority.Render);
    }

    internal bool Poll()
    {
        if (Window != 0 && _overlay is { Destroyed: false })
        {
            _missing = 0;
            Position();
            return true;
        }

        // Release the old HWND immediately, even while waiting for a replacement.
        if (_missing == 0) Detach();
        if (ProcessExited()) return false;
        // Allow a short window recreation gap, but never silently attach a restarted process.
        var next = FindGame(Path, _pid);
        if (next == 0 || ProcessId(next) != _pid)
            return ++_missing < 12;

        Attach(next);
        return true;
    }

    private bool ProcessExited()
    {
        try
        {
            using var game = Process.GetProcessById((int)_pid);
            return game.HasExited;
        }
        catch (ArgumentException) { return true; } // PID no longer exists.
        catch (Win32Exception) { return false; } // Keep the bounded window search if access is denied.
    }

    private void Position()
    {
        if (Frozen || _overlay is not { Destroyed: false } overlay) return;
        if (PInvoke.IsIconic(_target) || !PInvoke.IsWindowVisible(_target))
        {
            if (overlay.IsVisible) overlay.Hide();
            return;
        }
        bool found = overlay is LockWindow ? TryBounds(_target, out var bounds) : TryClient(_target, out bounds);
        if (found) overlay.Place(bounds);
        else if (overlay.IsVisible) overlay.Hide();
    }

    private void SaveDock(DockPosition dock)
    {
        _anchor = dock;
        _save(dock);
    }

    private void Detach()
    {
        if (!_hook.IsNull) { PInvoke.UnhookWinEvent(_hook); _hook = default; }
        _target = default;
        if (_overlay is { Destroyed: false }) _overlay.Close();
        _overlay = null;
        _execute?.Dispose();
        _execute = null;
        _commands = null;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Detach();
    }
}
