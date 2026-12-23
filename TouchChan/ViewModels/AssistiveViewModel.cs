using System.Windows;
using R3;
using TouchChan.Models;

namespace TouchChan.ViewModels;

internal enum AssistiveMode { Idle, Waiting, Pressed, Dragging, Docking, Opening, Menu, Closing }

internal readonly record struct AssistiveState(AssistiveMode Mode, Point Position, TouchMenu? Sheet = null,
    int Highlight = -1, bool Contact = false)
{
    public bool IsDot => Mode is AssistiveMode.Idle or AssistiveMode.Waiting or AssistiveMode.Pressed;
    public bool IsMenu => Mode is AssistiveMode.Menu or AssistiveMode.Opening;
    public bool AcceptsPress => Mode is AssistiveMode.Idle or AssistiveMode.Waiting or AssistiveMode.Menu or AssistiveMode.Opening;
    public MenuPage Page => Sheet?.Page ?? MenuPage.Home;
    public TouchMenu Menu => Sheet ?? throw new InvalidOperationException("No menu is open.");
}

/// <summary>One game's pointer, saved dock and menu. Positions are always client-relative DIPs.</summary>
internal sealed partial class AssistiveViewModel(DockPosition dock, Action<DockPosition> save,
    Action<MenuAction> execute, AssistiveOptions options) : IDisposable
{
    private DotDrag? _drag;
    private bool _lockedDrag, _secondTap;
    internal AssistiveOptions Options { get; private set; } = options;
    public ReactiveProperty<AssistiveState> State { get; } = new(new(AssistiveMode.Idle, default));
    public AssistiveLayout Layout { get; private set; }
    public Rect Frame => Layout.MenuFrame(State.Value.Position);
    private Point Anchor { get; set; }

    public void Configure(AssistiveOptions options)
    {
        Cancel();
        Options = options;
        var state = State.Value;
        if (state.IsMenu && state.Menu != options.Menus[state.Page])
            State.Value = state with { Sheet = options.Menus[state.Page] };
        else State.ForceNotify();
    }

    public void Resize(AssistiveLayout layout)
    {
        Layout = layout;
        Anchor = layout.Anchor(dock);
        var state = State.Value;
        if (state.Mode == AssistiveMode.Closing) FinishClosing();
        else if (state.IsMenu) State.Value = new(AssistiveMode.Menu, Anchor, state.Menu);
        else Rest();
        if (state == State.Value) State.ForceNotify();
    }

    public void Handle(PointerFrame pointer, double now)
    {
        var state = State.Value;
        if (pointer.Phase == PointerPhase.Canceled)
        {
            Cancel();
            return;
        }
        switch (state.Mode)
        {
            case AssistiveMode.Idle or AssistiveMode.Waiting when pointer.Phase == PointerPhase.Pressed:
                _secondTap = state.Mode == AssistiveMode.Waiting;
                _drag = new(pointer.Position, Anchor, now);
                _lockedDrag = false;
                State.Value = new(AssistiveMode.Pressed, Anchor, Contact: true);
                break;
            case AssistiveMode.Pressed:
            case AssistiveMode.Dragging:
                TrackDot(pointer, now);
                break;
            case AssistiveMode.Opening:
            case AssistiveMode.Menu:
                TrackMenu(pointer);
                break;
        }
    }

    private void TrackDot(PointerFrame pointer, double now)
    {
        if (_drag is not { } drag) return;
        bool exited = !Layout.Contains(pointer.Position);
        if (Options.Locked)
        {
            if (pointer.Delta.LengthSquared >= 100) _lockedDrag = true;
            if (exited || _lockedDrag && pointer.IsFinal) Rest();
            else if (pointer.IsFinal) Tap();
            return;
        }
        drag.Move(exited ? Layout.ExitPoint(drag.Last, pointer.Position) : pointer.Position, Layout);
        if (!pointer.IsFinal && !exited)
        {
            if (drag.Moving) State.Value = new(AssistiveMode.Dragging, drag.Origin, Contact: true);
            return;
        }

        _drag = null;
        if (!exited && drag.IsTap(now))
        {
            Tap();
            return;
        }
        // Releasing outside the client drops at the first edge crossed, without a fling.
        Drop(exited ? Layout.Closest(drag.Origin + Layout.Radius, true) : drag.Release(Layout, dock));
    }

    private void Tap()
    {
        _drag = null;
        if (Options.DoubleTap is { } shortcut)
        {
            if (_secondTap) Invoke(shortcut);
            else State.Value = new(AssistiveMode.Waiting, Anchor);
        }
        else SingleTap();
    }

    public void SingleTap()
    {
        if (Options.Menus.Buttons is [var only]) Invoke(only);
        else State.Value = new(AssistiveMode.Opening, Anchor, Options.Menus[MenuPage.Home]);
    }

    private void Invoke(MenuChoice choice)
    {
        switch (choice.Target)
        {
            case MenuPage page: State.Value = new(AssistiveMode.Opening, Anchor, Options.Menus[page]); break;
            case MenuAction action: Rest(); execute(action); break;
        }
    }

    private void Drop(Point raw)
    {
        dock = Layout.Remember(raw);
        Anchor = Layout.Validate(raw);
        save(dock);
        State.Value = new(AssistiveMode.Docking, Anchor);
    }

    public void Cancel()
    {
        if (_drag is { Moving: true } drag)
        {
            _drag = null;
            Drop(Layout.Closest(drag.Origin + Layout.Radius, true));
        }
        else if (_drag != null || State.Value.Mode == AssistiveMode.Waiting) Rest();
        else if (State.Value.Contact) State.Value = State.Value with { Contact = false, Highlight = -1 };
    }

    public void AnimationEnded()
    {
        switch (State.Value.Mode)
        {
            case AssistiveMode.Opening: State.Value = State.Value with { Mode = AssistiveMode.Menu }; break;
            case AssistiveMode.Docking: Rest(); break;
            case AssistiveMode.Closing: FinishClosing(); break;
        }
    }

    private void Rest()
    {
        _drag = null;
        State.Value = new(AssistiveMode.Idle, Anchor);
    }

    public void Dispose() => State.Dispose();
}
