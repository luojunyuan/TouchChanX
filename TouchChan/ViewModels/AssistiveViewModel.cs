using System.Windows;
using R3;
using TouchChan.Models;

namespace TouchChan.ViewModels;

internal enum AssistiveMode { Idle, Pressed, Dragging, Docking, Opening, Menu, Closing }

internal readonly record struct AssistiveState(AssistiveMode Mode, Point Position, MenuPage Page = MenuPage.Home)
{
    public bool IsDot => Mode is AssistiveMode.Idle or AssistiveMode.Pressed;
    public bool IsMenu => Mode is AssistiveMode.Menu or AssistiveMode.Opening;
    public bool AcceptsPress => Mode is AssistiveMode.Idle or AssistiveMode.Menu;
}

/// <summary>Decides what a press, release or completed animation means. No HWND or animation clocks.</summary>
internal sealed class AssistiveViewModel(DockPosition dock, Action<DockPosition> save, Action<MenuAction> execute)
{
    private const double DragThreshold = 5;
    private MenuAction? _afterClose;
    public ReactiveProperty<AssistiveState> State { get; } = new();
    public AssistiveLayout Layout { get; private set; }
    private Point Anchor => Layout.Anchor(dock);

    public void Resize(AssistiveLayout layout)
    {
        Layout = layout;
        var state = State.Value;
        if (state.Mode == AssistiveMode.Closing) FinishClosing();
        else if (state.IsMenu) State.Value = new(AssistiveMode.Menu, Layout.Center, state.Page);
        else Rest();
        if (state == State.Value) State.ForceNotify();
    }

    public void Handle(PointerFrame pointer, bool inside, MenuTarget? item)
    {
        var state = State.Value;
        switch (state.Mode)
        {
            case AssistiveMode.Idle when pointer.Phase == PointerPhase.Pressed:
                State.Value = new(AssistiveMode.Pressed, Anchor);
                break;
            case AssistiveMode.Pressed:
            case AssistiveMode.Dragging:
                MoveDot(pointer);
                break;
            case AssistiveMode.Menu when pointer.Phase == PointerPhase.Released:
                if (!inside) Close();
                else if (item is { } action) Select(action);
                break;
        }
    }

    private void MoveDot(PointerFrame pointer)
    {
        var state = State.Value;
        if (pointer.Phase == PointerPhase.Canceled)
        {
            if (state.Mode == AssistiveMode.Dragging) Dock(state.Position);
            else Rest();
            return;
        }

        if (state.Mode == AssistiveMode.Pressed && pointer.Delta.Length < DragThreshold)
        {
            if (pointer.IsFinal) State.Value = new(AssistiveMode.Opening, Layout.Center);
            return;
        }

        var position = Layout.Clamp(Anchor + pointer.Delta);
        if (pointer.IsFinal) Dock(position);
        else State.Value = new(AssistiveMode.Dragging, position);
    }

    private void Dock(Point position)
    {
        dock = Layout.NearestEdge(position);
        save(dock);
        State.Value = new(AssistiveMode.Docking, Anchor);
    }

    private void Select(MenuTarget target)
    {
        switch (target)
        {
            case MenuPage page:
                State.Value = new(AssistiveMode.Menu, Layout.Center, page);
                break;
            case MenuAction action when TouchMenu.CanRepeat(action):
                execute(action);
                break;
            case MenuAction action:
                Close(action);
                break;
        }
    }

    private void Close(MenuAction? action = null)
    {
        _afterClose = action;
        State.Value = new(AssistiveMode.Closing, Anchor, State.Value.Page);
    }

    public void AnimationEnded()
    {
        switch (State.Value.Mode)
        {
            case AssistiveMode.Opening: State.Value = new(AssistiveMode.Menu, Layout.Center); break;
            case AssistiveMode.Docking: Rest(); break;
            case AssistiveMode.Closing: FinishClosing(); break;
        }
    }

    private void FinishClosing()
    {
        var action = _afterClose;
        _afterClose = null;
        Rest();
        if (action is { } command) execute(command);
    }

    private void Rest() => State.Value = new(AssistiveMode.Idle, Anchor);
}
