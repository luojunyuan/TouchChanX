using System.Windows;
using System.Windows.Media;
using TouchChan.Models;
using static TouchChan.Overlays.Artwork;

namespace TouchChan.Overlays;

internal readonly record struct Scene(Rect Ball, Rect Target, DotStyle Style, TouchMenu Current,
    double Progress = 1, int Highlight = -1, TouchMenu? Previous = null, double PageTime = 1,
    bool Returning = false, double Volume = -1, double MeterOpacity = 1, bool Closing = false)
{
    public Rect Body
    {
        get
        {
            double side = Ball.Width + (Target.Width - Ball.Width) * Progress;
            Point c = AssistiveMotion.Between(Mid(Ball), Mid(Target), Progress);
            return new Rect(c.X - side / 2, c.Y - side / 2, side, side);
        }
    }
}

/// <summary>Retain each page's glyph runs and icons. Animate only offsets, opacity and bounds.</summary>
internal sealed class PanelVisual : ContainerVisual
{
    private readonly RectangleGeometry _shape = new();
    private readonly GeometryDrawing _body, _backdrop;
    private readonly DrawingVisual _matte;
    private readonly DrawingVisual _shadow = new();
    private readonly ScaleTransform _shadowScale = new(), _contentScale = new();
    private readonly DrawingVisual _nubbit = new();
    private readonly ContainerVisual _pages = new();
    private readonly DrawingVisual _meter = new();
    private readonly Dictionary<MenuPage, Page> _cache = [];
    private Page? _current, _previous;
    private const int Side = AssistiveLayout.MenuSide;
    private double _volume = -1;
    private Rect _lastBody;

    public PanelVisual()
    {
        _body = new GeometryDrawing(Ink, null, _shape);
        _backdrop = new GeometryDrawing(null, null, _shape);
        _shadow.Transform = _shadowScale;
        Children.Add(_shadow);
        var clip = new ContainerVisual { Clip = _shape };
        _matte = Draw(dc => dc.DrawDrawing(_backdrop));
        clip.Children.Add(_matte);
        clip.Children.Add(Draw(dc => dc.DrawDrawing(_body)));
        clip.Children.Add(_nubbit);
        _pages.Transform = _contentScale;
        clip.Children.Add(_pages);
        _meter.Transform = _contentScale;
        clip.Children.Add(_meter);
        Children.Add(clip);
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
    }

    public void SetBackdrop(Brush? backdrop)
    {
        _backdrop.Brush = backdrop;
        _body.Brush = backdrop == null ? Ink : MenuTint;
    }

    public void Update(in Scene s)
    {
        double q = s.Progress;
        var r = s.Body;
        if (_shape.RadiusX != s.Style.CornerRadius)
        {
            _shape.RadiusX = _shape.RadiusY = s.Style.CornerRadius;
            double center = s.Style.CenterDiameter;
            using (var image = _nubbit.RenderOpen())
                image.DrawImage(CenterImage(s.Style), new Rect(-center / 2, -center / 2, center, center));
            double span = Side + 2 * Padding;
            using var dc = _shadow.RenderOpen();
            dc.DrawImage(Shadow(Side, _shape.RadiusX), new Rect(-span / 2, -span / 2, span, span));
        }
        // During a page change only icon offsets and page opacity need updating.
        // Reassigning identical dependency properties would box their values on every frame.
        double k = s.Target.Width / Side;
        if (_lastBody != r || _matte.Opacity != q)
        {
            _lastBody = r;
            Offset = (Vector)Mid(r);
            _shape.Rect = new Rect(-r.Width / 2, -r.Height / 2, r.Width, r.Height);
            _body.Pen = q > .8 ? Artwork.Edge : null;
            _shadow.Opacity = q > .9 ? 1 : 0;
            if (q > .9) _shadowScale.ScaleX = _shadowScale.ScaleY = r.Width / Side;
            _matte.Opacity = q;
            _nubbit.Opacity = 1 - q;
        }
        if (_contentScale.ScaleX != k) _contentScale.ScaleX = _contentScale.ScaleY = k;
        if (q < 1)
        {
            int index = s.Current.Items.Length switch { 4 => 2, 8 => 1, _ => 0 };
            double half = (Side + 60 - s.Style.CenterDiameter) / 2d;
            _nubbit.Offset = s.Closing ? default :
                (s.Current.Items[index].Center - new Point(half, half)) * (q * k);
        }

        if (!ReferenceEquals(_current?.Sheet, s.Current) || !ReferenceEquals(_previous?.Sheet, s.Previous))
        {
            var old = s.Previous == null ? null : Resolve(s.Previous);
            _current = Resolve(s.Current);
            _previous = old;
            _pages.Children.Clear();
            if (old != null) _pages.Children.Add(old);
            _pages.Children.Add(_current);
        }
        bool meter = s.Volume >= 0;
        if (_previous != null)
        {
            double v = AssistiveMotion.Classic(s.PageTime, true);
            _previous.Move(q, (1 - v) * q, s.Returning ? 1 - v : 1, -1, meter);
            _current!.Move(q, s.Returning ? q * AssistiveMotion.Ease((s.PageTime - .25) / .2) : q,
                s.Returning ? 1 : v, s.Highlight, meter);
        }
        else _current!.Move(q, q, 1, s.Highlight, meter);

        _meter.Opacity = meter ? s.MeterOpacity * q : 0;
        if (meter && s.Volume != _volume)
        {
            _volume = s.Volume;
            using var dc = _meter.RenderOpen();
            dc.DrawRoundedRectangle(Track, null, new Rect(-36, -3, 72, 6), 3, 3);
            if (_volume > 0) dc.DrawRoundedRectangle(Brushes.White, null, new Rect(-36, -3, 72 * _volume, 6), 3, 3);
        }
    }

    private Page Resolve(TouchMenu sheet)
    {
        if (!_cache.TryGetValue(sheet.Page, out var page) || page.Sheet != sheet)
            _cache[sheet.Page] = page = new Page(sheet);
        return page;
    }

    private sealed class Page : ContainerVisual
    {
        public TouchMenu Sheet { get; }
        private readonly DrawingVisual[] _icons;
        private readonly Point _mid;
        private int _highlight = -1;
        private double _q = -1, _spread = -1;
        private bool _meter;

        public Page(TouchMenu sheet)
        {
            Sheet = sheet;
            _mid = new Point(Side / 2d, Side / 2d);
            _icons = new DrawingVisual[sheet.Items.Length];
            for (int i = 0; i < _icons.Length; i++)
            {
                Children.Add(_icons[i] = new DrawingVisual());
                Paint(i, false);
            }
        }

        private void Paint(int index, bool hi)
        {
            if (index < 0) return;
            using var dc = _icons[index].RenderOpen();
            dc.DrawDrawing(ItemDrawing(Sheet.Items[index], hi));
        }

        public void Move(double q, double opacity, double spread, int highlight, bool meter)
        {
            Opacity = opacity;
            if (highlight != _highlight)
            {
                Paint(_highlight, false);
                Paint(highlight, true);
                _highlight = highlight;
            }
            if (_q == q && _spread == spread && _meter == meter) return;
            _q = q; _spread = spread; _meter = meter;
            for (int i = 0; i < _icons.Length; i++)
            {
                var item = Sheet.Items[i];
                if (item.IsBack) _icons[i].Opacity = meter ? 0 : 1;
                _icons[i].Offset = (AssistiveMotion.Between(Sheet.Entry, item.Center, spread) - _mid) * q;
            }
        }
    }
}
