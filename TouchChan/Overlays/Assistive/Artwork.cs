using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TouchChan.Models;

namespace TouchChan.Overlays;

internal readonly record struct DotStyle(bool Legacy)
{
    public double CornerRadius => AssistiveLayout.DotDiameter * (Legacy ? 13d / 60 : .5);
    public double CenterDiameter => Legacy ? 43 : 54;
}

/// <summary>Shared WPF resources. The original PNGs encode alpha coverage at 3x.</summary>
internal static class Artwork
{
    public static readonly Brush BallInk = Solid(0xDD202022), Ink = Solid(0xEE232326);
    public static readonly Brush MenuTint = Solid(0xD01B1B20);
    public static readonly Brush Track = Solid(0x59FFFFFF), Selected = Solid(0xFF5EC9F5), Blue = Solid(0xFF40ABFD);
    public static readonly Pen Edge = Freeze(new Pen(Solid(0x18FFFFFF), .6));
    public static readonly Typeface Face = new(App.TextFont,
        FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
    private static readonly Typeface Symbols = new("Segoe Fluent Icons, Segoe MDL2 Assets");
    private static readonly Dictionary<(string, bool), BitmapSource> Icons = [];
    private static readonly Dictionary<(string, string, bool), DrawingGroup> Items = [];
    private static readonly Dictionary<(int, int), BitmapSource> Shadows = [];
    private static readonly DrawingImage PadCenter = CreatePadCenter();

    // Keep the 30% and 50% white rings of the original 43 pt mask at the
    // larger Pad size without resampling the one-pixel gaps in its bitmap.
    private static DrawingImage CreatePadCenter()
    {
        var drawing = new DrawingGroup();
        using (var dc = drawing.Open())
        {
            var center = new Point(27, 27);
            dc.DrawEllipse(Solid(0x4DFFFFFF), null, center, 27, 27);
            dc.DrawEllipse(Solid(0x49FFFFFF), null, center, 22.5, 22.5);
            dc.DrawEllipse(Brushes.White, null, center, 17.75, 17.75);
        }
        return Freeze(new DrawingImage(drawing));
    }

    public static ImageSource CenterImage(DotStyle style) =>
        style.Legacy ? Icon("NubbitCenter") : PadCenter;

    public static T Freeze<T>(T value) where T : Freezable { value.Freeze(); return value; }
    public static SolidColorBrush Solid(uint argb) => Freeze(new SolidColorBrush(
        Color.FromArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb)));
    public static Point Mid(Rect r) => new(r.X + r.Width * .5, r.Y + r.Height * .5);
    public static DrawingVisual Draw(Action<DrawingContext> draw)
    {
        var v = new DrawingVisual();
        using var dc = v.RenderOpen();
        draw(dc);
        return v;
    }

    public static BitmapSource Icon(string name, bool highlighted = false)
    {
        if (Icons.TryGetValue((name, highlighted), out var cached)) return cached;
        var uri = new Uri($"pack://application:,,,/TouchChan;component/Images/Assistive/{name}.png");
        var frame = BitmapFrame.Create(uri, BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad);
        BitmapSource source = frame.Format == PixelFormats.Bgra32 ? frame :
            new FormatConvertedBitmap(frame, PixelFormats.Bgra32, null, 0);
        int w = source.PixelWidth, h = source.PixelHeight;
        byte[] data = new byte[w * h * 4];
        source.CopyPixels(data, w * 4, 0);
        // Decode once. Premultiply before interpolation to preserve the soft mask edges.
        foreach (bool hi in (ReadOnlySpan<bool>)[false, true])
        {
            for (int i = 0; i < data.Length; i += 4)
            {
                int a = data[i + 3];
                data[i] = (byte)(hi ? (245 * a + 127) / 255 : a);
                data[i + 1] = (byte)(hi ? (201 * a + 127) / 255 : a);
                data[i + 2] = (byte)(hi ? (94 * a + 127) / 255 : a);
            }
            Icons[(name, hi)] = Freeze(BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, data, w * 4));
        }
        return Icons[(name, highlighted)];
    }

    public static DrawingGroup ItemDrawing(MenuItemModel item, bool highlighted)
    {
        var key = (item.Image, item.Label, highlighted);
        if (Items.TryGetValue(key, out var cached)) return cached;

        var graphic = new DrawingGroup();
        using (var dc = graphic.Open())
        {
            if (item.Image.Length == 1)
            {
                var glyph = Text(item.Image, Symbols, 44, highlighted ? Selected : Brushes.White);
                dc.DrawText(glyph, new Point(-glyph.Width / 2, -glyph.Height / 2));
            }
            else dc.DrawImage(Icon(item.Image, highlighted), new Rect(-30, -30, 60, 60));

            if (item.Label.Length > 0)
            {
                var label = Text(item.Label, Face, 16, highlighted ? Blue : Brushes.White);
                // Keep eight-position pages readable with longer localized captions.
                if (label.Width > 108) label.SetFontSize(16 * 108 / label.Width);
                dc.DrawText(label, new Point(-label.Width / 2, 32 + (20 - label.Height) / 2 - .4));
            }
        }
        return Items[key] = Freeze(graphic);
    }

    private static FormattedText Text(string text, Typeface face, double size, Brush brush) =>
        new(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, face, size, brush, 1);

    // Precompute one outer alpha mask per size. Only the finished texture is scaled
    // during the last 10% of the expansion, avoiding a live blur on every frame.
    public const int Padding = 26;
    public static BitmapSource Shadow(int side, double radius)
    {
        var key = (side, (int)radius);
        if (Shadows.TryGetValue(key, out var value)) return value;
        int n = side + 2 * Padding;
        byte[] pixels = new byte[n * n * 4];
        double flat = side * .5 - radius;
        double Distance(double x, double y)
        {
            double dx = Math.Max(0, Math.Abs(x) - flat), dy = Math.Max(0, Math.Abs(y) - flat);
            return Math.Sqrt(dx * dx + dy * dy) - radius;
        }
        // Gaussian tail, sigma ~6 DIP, with the original 5 DIP vertical offset.
        for (int row = 0; row < n; row++)
        for (int col = 0; col < n; col++)
        {
            double x = col + .5 - n * .5, y = row + .5 - n * .5;
            if (Distance(x, y) < 0) continue;
            double z = Distance(x, y - 5) / 6;
            double opacity = 23 * (1 - Math.Tanh(.797885 * (z + .044715 * z * z * z)));
            pixels[(row * n + col) * 4 + 3] = (byte)Math.Round(opacity);
        }
        return Shadows[key] = Freeze(BitmapSource.Create(n, n, 96, 96, PixelFormats.Pbgra32, null, pixels, 4 * n));
    }
}
