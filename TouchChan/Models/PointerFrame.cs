using System.Windows;

namespace TouchChan.Models;

internal enum PointerPhase { Pressed, Moved, Released, Canceled }

internal readonly record struct PointerFrame(PointerPhase Phase, Point Start, Point Position)
{
    public Vector Delta => Position - Start;
    public bool IsFinal => Phase is PointerPhase.Released or PointerPhase.Canceled;
}
