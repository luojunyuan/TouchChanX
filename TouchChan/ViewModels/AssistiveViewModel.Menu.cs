using TouchChan.Models;

namespace TouchChan.ViewModels;

internal sealed partial class AssistiveViewModel
{
    private MenuAction? _afterClose;
    private int _repeat = -1;

    private MenuAction? Repeating
    {
        get
        {
            var state = State.Value;
            return state.Contact && _repeat >= 0 && _repeat == state.Highlight &&
                state.Menu.Items[_repeat].Target is MenuAction action ? action : null;
        }
    }

    private void TrackMenu(PointerFrame pointer)
    {
        var state = State.Value;
        bool inside = Frame.Contains(pointer.Position);
        int hit = state.Menu.HitTest(pointer.Position, Frame);

        if (pointer.Phase == PointerPhase.Pressed)
        {
            if (!inside) { Close(); return; }
            _repeat = hit >= 0 && state.Menu.Items[hit].Target is MenuAction action && TouchMenu.CanRepeat(action)
                ? hit : -1;
            State.Value = state with { Highlight = hit, Contact = true };
            if (Repeating is { } first) execute(first);
            return;
        }

        if (!state.Contact) return;
        if (!pointer.IsFinal)
        {
            State.Value = state with { Highlight = hit };
            return;
        }

        State.Value = state with { Highlight = -1, Contact = false };
        if (_repeat >= 0) return;
        if (!inside) Close();
        else if (hit >= 0) Select(state.Menu.Items[hit].Target);
    }

    private void Repeat(MenuAction action)
    {
        if (Repeating == action) execute(action);
    }

    public void Back()
    {
        var state = State.Value;
        if (!state.IsMenu || state.Contact) return;
        if (state.Page == MenuPage.Home) Close();
        else Select(state.Menu.Parent);
    }

    private void Select(MenuTarget target)
    {
        switch (target)
        {
            case MenuPage page:
                State.Value = new(AssistiveMode.Menu, Anchor, Options.Menus[page]);
                break;
            case MenuAction action when TouchMenu.CanRepeat(action):
                execute(action);
                break;
            case MenuAction action:
                Close(action);
                break;
        }
    }

    public void Close(MenuAction? action = null)
    {
        if (!State.Value.IsMenu) return;
        _afterClose = action;
        State.Value = new(AssistiveMode.Closing, Anchor, State.Value.Menu);
    }

    private void FinishClosing()
    {
        var action = _afterClose;
        _afterClose = null;
        Rest();
        if (action is { } command) execute(command);
    }
}
