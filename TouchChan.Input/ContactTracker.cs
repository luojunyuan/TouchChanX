using System.Drawing;

namespace TouchChan.Input;

public enum TouchAction { Tap, RightClick, Space, ScrollUp, ScrollDown }

internal readonly record struct RawPoint(int ContactIdentifier, bool IsTip, Point Point);

/// <summary>One action after the last finger lifts. Reject the whole chord if a contact leaves the game.</summary>
internal sealed class ContactTracker(Func<Point, bool> hitTest, Action<TouchAction, Point> report)
{
    private readonly Dictionary<int, Point> _starts = [];
    private readonly Dictionary<int, Point> _ends = [];
    private readonly HashSet<int> _active = [];
    private long _startTime;
    private bool _rejected, _moved;

    public bool Tracking => _active.Count != 0;

    public void Reset()
    {
        _starts.Clear();
        _ends.Clear();
        _active.Clear();
        _rejected = _moved = false;
    }

    public void Update(IReadOnlyList<RawPoint> frame)
    {
        var now = Environment.TickCount64;
        if (now - _startTime > 5000 && Tracking)
        {
            // Treat a missing lift report as cancellation, never as a fresh click.
            Reset();
            _rejected = true;
        }
        if (_active.Count == 0) _startTime = now;
        foreach (var p in frame)
        {
            var id = p.ContactIdentifier;
            if (p.IsTip)
            {
                if (_starts.ContainsKey(id) && !_active.Contains(id)) _rejected = true;
                _active.Add(id);
                _starts.TryAdd(id, p.Point);
            }
            else if (!_active.Remove(id)) continue;
            _ends[id] = p.Point;
            if (!hitTest(p.Point) || _starts.Count > 3) _rejected = true;
            var start = _starts[id];
            _moved |= Math.Abs(p.Point.X - start.X) > 18 || Math.Abs(p.Point.Y - start.Y) > 18;
        }

        if (_active.Count > 0) return;
        var origin = _starts.Values.FirstOrDefault();
        var elapsed = now - _startTime;
        TouchAction? action = null;
        if (!_rejected && _starts.Count > 0 && hitTest(origin))
        {
            if (!_moved && elapsed < 550)
                action = _starts.Count switch { 1 => TouchAction.Tap, 2 => TouchAction.RightClick, 3 => TouchAction.Space, _ => null };
            else if (_starts.Count == 2 && elapsed < 1500)
            {
                var distances = _starts.Select(pair => _ends[pair.Key].Y - pair.Value.Y).ToArray();
                var dy = distances.MaxBy(Math.Abs);
                if (Math.Abs(dy) > 60 && distances.All(y => Math.Sign(dy) * y >= -18) &&
                    _starts.All(pair => Math.Abs(_ends[pair.Key].X - pair.Value.X) < Math.Abs(dy) * 0.65))
                    action = dy < 0 ? TouchAction.ScrollUp : TouchAction.ScrollDown;
            }
        }
        Reset();
        if (action is { } value) report(value, origin);
    }
}
