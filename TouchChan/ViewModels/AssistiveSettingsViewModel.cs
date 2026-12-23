using R3;
using TouchChan.Models;

namespace TouchChan.ViewModels;

public sealed class AssistiveSettingsViewModel : IDisposable
{
    private readonly ReactiveProperty<TouchMenus> _menus;
    internal ReadOnlyReactiveProperty<AssistiveOptions> Options { get; }
    public BindableReactiveProperty<bool> LegacyDot { get; }
    public BindableReactiveProperty<bool> Locked { get; }
    public BindableReactiveProperty<bool> ReduceMotion { get; }
    public BindableReactiveProperty<double> Opacity { get; }
    public BindableReactiveProperty<string> DoubleTap { get; }
    public BindableReactiveProperty<MenuSlot[]> Slots { get; }
    public ReactiveCommand Add { get; }
    public ReactiveCommand Remove { get; }
    public ReactiveCommand Reset { get; }
    public IReadOnlyList<KeyValuePair<string, string>> Shortcuts { get; }

    internal AssistiveSettingsViewModel(AppSettings state)
    {
        var settings = state.Assistive ?? new();
        LegacyDot = new(state.LegacyDot);
        Locked = new(settings.Locked);
        ReduceMotion = new(settings.ReduceMotion);
        Opacity = new(Math.Clamp(settings.IdleOpacity, .15, 1));
        Shortcuts = [new("", Strings.NoAction), .. MenuSlot.Choices
            .Where(item => item.Target is not MenuAction.CloseGame)
            .Select(item => new KeyValuePair<string, string>(item.Id, item.Label))];

        DoubleTap = new(Shortcuts.FirstOrDefault(item => item.Key == settings.DoubleTap).Key ?? "");
        _menus = new(TouchMenus.From(settings.Menu));
        Options = Observable.CombineLatest(LegacyDot, Locked, ReduceMotion, Opacity, DoubleTap, _menus,
            static (legacy, locked, reduce, opacity, shortcut, menus) =>
                new AssistiveOptions(legacy, locked, reduce, opacity, MenuChoice.Lookup(shortcut), menus))
            .ToReadOnlyReactiveProperty();

        Slots = _menus.Select(BuildSlots).ToBindableReactiveProperty([]);
        Add = _menus.Select(m => m.Buttons.Length < 8).ToReactiveCommand();
        Add.Subscribe(_ =>
        {
            var buttons = _menus.Value.Buttons;
            if (buttons.Length == 8) return;
            var next = MenuSlot.Choices.First(c => !buttons.Contains(c));
            _menus.Value = new([.. buttons, next]);
        });
        Remove = _menus.Select(m => m.Buttons.Length > 1).ToReactiveCommand();
        Remove.Subscribe(_ =>
        {
            if (_menus.Value.Buttons.Length > 1) _menus.Value = new(_menus.Value.Buttons[..^1]);
        });
        Reset = new(_ => _menus.Value = TouchMenus.Default);
    }

    private MenuSlot[] BuildSlots(TouchMenus menus) =>
        [.. menus[MenuPage.Home].Items.Select((item, index) => new MenuSlot(item, choice =>
        {
            var buttons = _menus.Value.Buttons;
            if (index >= buttons.Length || buttons[index] == choice) return;
            MenuChoice[] edited = [.. buttons];
            int existing = Array.IndexOf(edited, choice);
            if (existing >= 0) edited[existing] = buttons[index];
            edited[index] = choice;
            _menus.Value = new(edited);
        }))];

    internal DotSettings Snapshot() => new()
    {
        Locked = Locked.Value,
        ReduceMotion = ReduceMotion.Value,
        IdleOpacity = Opacity.Value,
        DoubleTap = string.IsNullOrEmpty(DoubleTap.Value) ? null : DoubleTap.Value,
        Menu = [.. _menus.Value.Buttons.Select(item => item.Id)]
    };

    public void Dispose()
    {
        Options.Dispose();
        Slots.Dispose();
        Add.Dispose();
        Remove.Dispose();
        Reset.Dispose();
        _menus.Dispose();
        LegacyDot.Dispose();
        Locked.Dispose();
        ReduceMotion.Dispose();
        Opacity.Dispose();
        DoubleTap.Dispose();
    }
}

public sealed class MenuSlot
{
    internal static readonly MenuChoice[] Choices = [.. MenuChoice.All.Where(c => c.Target is not MenuPage.Move)];
    internal MenuItemModel Item { get; }
    internal ReactiveCommand<MenuChoice> Assign { get; }
    public double Left => Item.Center.X - 53;
    public double Top => Item.Center.Y - 38;
    public string Label => Item.Label;

    internal MenuSlot(MenuItemModel item, Action<MenuChoice> replace)
    {
        Item = item;
        Assign = new(replace);
    }
}
