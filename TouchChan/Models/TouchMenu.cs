using System.Windows;

namespace TouchChan.Models;

internal enum MenuPage { Home, Device, Game, Move }
internal readonly union MenuTarget(MenuPage, MenuAction);

internal enum MenuAction
{
    VolumeUp, VolumeDown, Screenshot, ShowDesktop, TaskView, QuickSettings, Touchpad,
    ToggleFullscreen, ToggleStretch, CloseGame, Dim, Brighten, LockGame,
    MoveUp, MoveDown, MoveLeft, MoveRight
}

internal sealed record MenuItemModel(MenuTarget Target, string Image, string Label, Point Center, Rect Hit)
{
    public bool IsBack => Image == "BackArrow";
}

/// <summary>The same 390-point coordinate space drives the drawing, page transitions and hit tests.</summary>
internal sealed class TouchMenu
{
    private const int Side = AssistiveLayout.MenuSide;
    private static readonly Point Middle = new(Side / 2, Side / 2);

    public MenuPage Page { get; }
    public MenuPage Parent { get; }
    public MenuItemModel[] Items { get; }
    public Point Entry { get; }

    public TouchMenu(MenuPage page, TouchMenu parent, params MenuTarget[] targets)
        : this(page, parent, Array.ConvertAll(targets, MenuChoice.Find)) { }

    public TouchMenu(MenuPage page, TouchMenu? parent, MenuChoice[] buttons)
    {
        Page = page;
        Parent = parent?.Page ?? page;
        Entry = parent?.Items.FirstOrDefault(item => item.Target.Equals((MenuTarget)page))?.Center ?? Middle;
        var spots = Anchors(buttons.Length);
        Items = new MenuItemModel[buttons.Length + (parent == null ? 0 : 1)];
        for (int i = 0; i < buttons.Length; i++)
        {
            var (target, icon, label) = buttons[i];
            var center = new Point(spots[i].X * Side, spots[i].Y * Side);
            var bounds = new Rect(center.X - 30, center.Y - 30, 60, 82);
            Items[i] = new(target, icon, label, center, Rect.Inflate(bounds, 20, 20));
        }
        if (parent != null)
            Items[^1] = new(Parent, "BackArrow", "", Middle, new(Middle.X - 50, Middle.Y - 50, 100, 100));
    }

    public MenuItemModel Find(MenuTarget target) => Items.First(item => item.Target.Equals(target));

    public int HitTest(Point p, Rect frame)
    {
        if (!frame.Contains(p)) return -1;
        var local = (Point)((p - frame.Location) * (Side / frame.Width));
        if (Page != MenuPage.Home && Math.Abs(local.X - Middle.X) < 23 && Math.Abs(local.Y - Middle.Y) < 23)
            return Items.Length - 1;
        for (int i = 0; i < Items.Length; i++)
            if (Items[i].Hit.Contains(local)) return i;
        return -1;
    }

    public Point Center(MenuTarget target, Rect frame) =>
        frame.Location + (Vector)Find(target).Center * (frame.Width / Side);

    internal static bool CanRepeat(MenuAction action) => action is
        MenuAction.MoveUp or MenuAction.MoveDown or MenuAction.MoveLeft or MenuAction.MoveRight or
        MenuAction.VolumeUp or MenuAction.VolumeDown or MenuAction.Dim or MenuAction.Brighten;

    // WpfTouch normalized positions. See TouchChan.Tests/Fixtures/Layout/centers.tsv.
    internal static Point[] Anchors(int count, bool device = false) => count switch
    {
        1 => [new(.5, .5)],
        2 => [new(.203, .47), new(.806, .47)],
        3 => [new(.5, .15), new(.203, .47), new(.806, .47)],
        4 => [new(.5, .15), new(.203, .47), new(.806, .47), new(.5, .771)],
        5 when device => [new(.5, .127), new(.161, .475), new(.854, .475), new(.331, .753), new(.669, .753)],
        6 when device => [new(.331, .127), new(.669, .127), new(.161, .475), new(.854, .475), new(.331, .753), new(.669, .753)],
        5 => [new(.217, .333), new(.5, .1358), new(.782, .333), new(.217, .645), new(.782, .645)],
        6 => [new(.217, .333), new(.5, .1358), new(.782, .333), new(.217, .645), new(.782, .645), new(.5, .769)],
        7 => [new(.205, .151), new(.794, .151), new(.205, .46), new(.794, .46), new(.205, .78), new(.5, .78), new(.794, .78)],
        8 => [new(.205, .151), new(.5, .151), new(.794, .151), new(.205, .46), new(.794, .46), new(.205, .78), new(.5, .78), new(.794, .78)],
        _ => throw new ArgumentOutOfRangeException(nameof(count))
    };
}
