using System.ComponentModel;
using System.Diagnostics;
using TouchChan.Input;
using TouchChan.Models;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;
using static TouchChan.Services.WindowsApi;
using static Windows.Win32.UI.WindowsAndMessaging.SET_WINDOW_POS_FLAGS;

namespace TouchChan.Services;

/// <summary>Commands belong to one game HWND. A recreated window has its own restore rectangle.</summary>
internal sealed class GameCommands(nint game, Action refresh, Action lockGame, Action<double> volumeChanged)
{
    private const SET_WINDOW_POS_FLAGS KeepZOrderAndFocus = SWP_ASYNCWINDOWPOS | SWP_NOZORDER | SWP_NOACTIVATE;
    private readonly HWND _window = new(game);
    private const int MoveStep = 8;
    private System.Drawing.Rectangle? _beforeStretch;
    public int Shade { get; private set; }

    public async ValueTask ExecuteAsync(MenuAction action)
    {
        if (PInvoke.GetForegroundWindow() != _window) Activate(game);
        if (PInvoke.GetForegroundWindow() != _window) return;

        if (action is MenuAction.VolumeDown or MenuAction.VolumeUp)
        {
            if (await Task.Run(() => EndpointVolume.Step(action)) is { } level)
            {
                volumeChanged(level);
                return;
            }
            if (PInvoke.GetForegroundWindow() != _window) return;
        }

        var keys = Shortcut(action);
        if (keys.Length > 0)
        {
            await InputSimulator.PressAsync(keys);
            return;
        }

        switch (action)
        {
            case MenuAction.Touchpad: OpenTouchpad(); break;
            case MenuAction.CloseGame: PInvoke.PostMessage(_window, PInvoke.WM_CLOSE, default, default); break;
            case MenuAction.ToggleStretch: Stretch(); break;
            case MenuAction.MoveLeft: Move(-MoveStep, 0); break;
            case MenuAction.MoveRight: Move(MoveStep, 0); break;
            case MenuAction.MoveUp: Move(0, -MoveStep); break;
            case MenuAction.MoveDown: Move(0, MoveStep); break;
            case MenuAction.LockGame:
                Shade = 0;
                refresh();
                lockGame();
                break;
            case MenuAction.Dim or MenuAction.Brighten:
                Shade = Math.Clamp(Shade + (action == MenuAction.Dim ? 1 : -1), 0, 6);
                refresh();
                break;
        }
    }

    private static VirtualKeyCode[] Shortcut(MenuAction action) => action switch
    {
        MenuAction.VolumeDown => [VirtualKeyCode.VolumeDown],
        MenuAction.VolumeUp => [VirtualKeyCode.VolumeUp],
        MenuAction.Screenshot => [VirtualKeyCode.LeftWindows, VirtualKeyCode.Shift, VirtualKeyCode.S],
        MenuAction.TaskView => [VirtualKeyCode.LeftWindows, VirtualKeyCode.Tab],
        MenuAction.QuickSettings => [VirtualKeyCode.LeftWindows, VirtualKeyCode.A],
        MenuAction.ShowDesktop => [VirtualKeyCode.LeftWindows, VirtualKeyCode.D],
        MenuAction.ToggleFullscreen => [VirtualKeyCode.Menu, VirtualKeyCode.Enter],
        _ => []
    };

    private static void OpenTouchpad()
    {
        try { Process.Start(new ProcessStartInfo("ms-virtualtouchpad:") { UseShellExecute = true }); }
        catch (Win32Exception ex) { Debug.WriteLine(ex); }
    }

    private void Move(int x, int y)
    {
        if (TryBounds(game, out var r))
            PInvoke.SetWindowPos(_window, default, r.Left + x, r.Top + y, 0, 0, KeepZOrderAndFocus | SWP_NOSIZE);
    }

    private void Stretch()
    {
        if (_beforeStretch is { } original)
        {
            if (PInvoke.SetWindowPos(_window, default, original.Left, original.Top, original.Width, original.Height, KeepZOrderAndFocus))
                _beforeStretch = null;
            return;
        }

        if (!TryBounds(game, out var rect) || !TryClient(game, out var client)) return;
        var display = Display(game);
        var scale = Math.Min((double)display.Width / client.Width, (double)display.Height / client.Height);
        int width = (int)(client.Width * scale), height = (int)(client.Height * scale);
        if (PInvoke.SetWindowPos(_window, default, display.Left + (display.Width - width) / 2 + rect.Left - client.Left,
            display.Top + (display.Height - height) / 2 + rect.Top - client.Top,
            width + rect.Width - client.Width, height + rect.Height - client.Height, KeepZOrderAndFocus))
            _beforeStretch = rect;
    }
}
