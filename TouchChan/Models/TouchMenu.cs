namespace TouchChan.Models;

internal enum MenuPage { Home, Device, Game, Move }
internal readonly union MenuTarget(MenuPage, MenuAction);

internal enum MenuAction
{
    VolumeUp, VolumeDown, Screenshot, ShowDesktop, TaskView, QuickSettings, Touchpad,
    ToggleFullscreen, ToggleStretch, CloseGame, Dim, Brighten, LockGame,
    MoveUp, MoveDown, MoveLeft, MoveRight
}

internal enum Cell
{
    TopLeft, Top, TopRight,
    Left, Center, Right,
    BottomLeft, Bottom, BottomRight
}

internal sealed record MenuItemModel(Cell Cell, MenuTarget Target, string Glyph, string Text)
{
    public int Row => (int)Cell / 3;
    public int Column => (int)Cell % 3;
    public bool IsBack => Cell == Cell.Center;
}

internal sealed record TouchMenu(MenuPage Page, MenuPage Parent, Cell Origin, MenuItemModel[] Items)
{
    internal static bool CanRepeat(MenuAction action) => action is
        MenuAction.MoveUp or MenuAction.MoveDown or MenuAction.MoveLeft or MenuAction.MoveRight or
        MenuAction.VolumeUp or MenuAction.VolumeDown or MenuAction.Dim or MenuAction.Brighten;

    // Each page opens from its entry on the parent page. The center always goes back.
    internal static TouchMenu For(MenuPage page) => page switch
    {
        MenuPage.Home => new(page, page, Cell.Center,
        [
            new(Cell.Top, MenuPage.Device, "\uE70A", Strings.MenuDevice),
            new(Cell.Left, MenuPage.Game, "\uE7FC", Strings.MenuGame),
            new(Cell.Right, MenuAction.Screenshot, "\uF406", Strings.MenuScreen),
            new(Cell.Bottom, MenuAction.ToggleFullscreen, "\uE740", Strings.MenuFull)
        ]),
        MenuPage.Device => new(page, MenuPage.Home, Cell.Top,
        [
            new(Cell.TopLeft, MenuAction.VolumeDown, "\uE993", Strings.MenuVolumeDown),
            new(Cell.Top, MenuAction.VolumeUp, "\uE995", Strings.MenuVolumeUp),
            new(Cell.TopRight, MenuAction.Screenshot, "\uF406", Strings.MenuScreen),
            new(Cell.Left, MenuAction.TaskView, "\uE7C4", Strings.MenuTasks),
            Back(MenuPage.Home),
            new(Cell.Right, MenuAction.QuickSettings, "\uE713", Strings.MenuQuick),
            new(Cell.BottomLeft, MenuAction.Touchpad, "\uEFA5", Strings.MenuPad),
            new(Cell.Bottom, MenuAction.ShowDesktop, "\uE7F4", Strings.MenuDesk)
        ]),
        MenuPage.Game => new(page, MenuPage.Home, Cell.Left,
        [
            new(Cell.Top, MenuAction.ToggleFullscreen, "\uE740", Strings.MenuFull),
            new(Cell.TopRight, MenuPage.Move, "\uE7C2", Strings.MenuMove),
            new(Cell.Left, MenuAction.ToggleStretch, "\uE799", Strings.MenuStretch),
            Back(MenuPage.Home),
            new(Cell.Right, MenuAction.CloseGame, "\uE8BB", Strings.MenuClose),
            new(Cell.BottomLeft, MenuAction.Dim, "\uED3A", Strings.MenuDim),
            new(Cell.Bottom, MenuAction.Brighten, "\uED39", Strings.MenuBright),
            new(Cell.BottomRight, MenuAction.LockGame, "\uE72E", Strings.MenuLock)
        ]),
        MenuPage.Move => new(page, MenuPage.Game, Cell.TopRight,
        [
            new(Cell.Top, MenuAction.MoveUp, "\uE70E", Strings.MenuUp),
            new(Cell.Left, MenuAction.MoveLeft, "\uE76B", Strings.MenuLeft),
            Back(MenuPage.Game),
            new(Cell.Right, MenuAction.MoveRight, "\uE76C", Strings.MenuRight),
            new(Cell.Bottom, MenuAction.MoveDown, "\uE70D", Strings.MenuDown)
        ]),
        _ => throw new ArgumentOutOfRangeException(nameof(page))
    };

    private static MenuItemModel Back(MenuPage to) => new(Cell.Center, to, "\uE72B", Strings.MenuBack);
}
