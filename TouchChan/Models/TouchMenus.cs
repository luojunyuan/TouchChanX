namespace TouchChan.Models;

internal sealed record MenuChoice(MenuTarget Target, string Image, string Label)
{
    // Persist language-neutral command names. UI text always follows the active resources.
    public string Id => Target switch
    {
        MenuPage page => page.ToString(),
        MenuAction action => action.ToString(),
        _ => throw new InvalidOperationException()
    };

    public static readonly MenuChoice[] All =
    [
        new(MenuPage.Device, "IconDevice_NHB", Strings.MenuDevice),
        new(MenuPage.Game, "\uE7FC", Strings.MenuGame),
        new(MenuAction.Screenshot, "IconScreenshot_NHB", Strings.MenuScreen),
        new(MenuAction.ToggleFullscreen, "\uE740", Strings.MenuFull),
        new(MenuAction.VolumeDown, "IconVolumeDown", Strings.MenuVolumeDown),
        new(MenuAction.VolumeUp, "IconVolumeUp", Strings.MenuVolumeUp),
        new(MenuAction.TaskView, "IconAppSwitcher_NHB", Strings.MenuTasks),
        new(MenuAction.QuickSettings, "IconControlCenter", Strings.MenuQuick),
        new(MenuAction.Touchpad, "IconGestures", Strings.MenuPad),
        new(MenuAction.ShowDesktop, "IconHome", Strings.MenuDesk),
        new(MenuPage.Move, "\uE7C2", Strings.MenuMove),
        new(MenuAction.ToggleStretch, "\uE799", Strings.MenuStretch),
        new(MenuAction.CloseGame, "\uE8BB", Strings.MenuClose),
        new(MenuAction.Dim, "\uED3A", Strings.MenuDim),
        new(MenuAction.Brighten, "\uED39", Strings.MenuBright),
        new(MenuAction.LockGame, "IconLock", Strings.MenuLock),
        new(MenuAction.MoveUp, "\uE70E", Strings.MenuUp),
        new(MenuAction.MoveLeft, "\uE76B", Strings.MenuLeft),
        new(MenuAction.MoveRight, "\uE76C", Strings.MenuRight),
        new(MenuAction.MoveDown, "\uE70D", Strings.MenuDown),
    ];

    public static MenuChoice? Lookup(string? id) =>
        string.IsNullOrEmpty(id) ? null : Array.Find(All, item => item.Id == id && item.Target is not MenuPage.Move);
    public static MenuChoice Find(MenuTarget target) => Array.Find(All, item => item.Target.Equals(target))!;
}

/// <summary>Build once per menu edit and share the immutable pages across games.</summary>
internal sealed class TouchMenus
{
    public static readonly TouchMenus Default = new(
    [
        MenuChoice.Find(MenuPage.Game), MenuChoice.Find(MenuAction.Screenshot), MenuChoice.Find(MenuPage.Device),
        MenuChoice.Find(MenuAction.VolumeDown), MenuChoice.Find(MenuAction.VolumeUp), MenuChoice.Find(MenuAction.ToggleFullscreen)
    ]);

    private readonly TouchMenu _home, _device, _game, _move;
    public MenuChoice[] Buttons { get; }

    public static TouchMenus From(string[]? ids)
    {
        if (ids is not { Length: >= 1 and <= 8 }) return Default;
        var choices = new MenuChoice[ids.Length];
        for (int i = 0; i < ids.Length; i++)
        {
            if (MenuChoice.Lookup(ids[i]) is not { } choice) return Default;
            if (Array.IndexOf(choices, choice, 0, i) >= 0) return Default;
            choices[i] = choice;
        }
        return new(choices);
    }

    public TouchMenus(MenuChoice[] buttons)
    {
        Buttons = buttons;
        _home = new(MenuPage.Home, null, buttons);
        _device = new(MenuPage.Device, _home,
            MenuAction.VolumeDown, MenuAction.VolumeUp, MenuAction.TaskView, MenuAction.QuickSettings,
            MenuAction.Touchpad, MenuAction.ShowDesktop, MenuAction.Screenshot);
        _game = new(MenuPage.Game, _home,
            MenuAction.ToggleFullscreen, MenuPage.Move, MenuAction.ToggleStretch, MenuAction.CloseGame,
            MenuAction.Dim, MenuAction.Brighten, MenuAction.LockGame);
        _move = new(MenuPage.Move, _game,
            MenuAction.MoveUp, MenuAction.MoveLeft, MenuAction.MoveRight, MenuAction.MoveDown);
    }

    public TouchMenu this[MenuPage page] => page switch
    {
        MenuPage.Home => _home,
        MenuPage.Device => _device,
        MenuPage.Game => _game,
        MenuPage.Move => _move,
        _ => throw new ArgumentOutOfRangeException(nameof(page))
    };
}
