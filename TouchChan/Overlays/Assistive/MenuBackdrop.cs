using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Rect = System.Drawing.Rectangle;

namespace TouchChan.Overlays;

/// <summary>Sample only the menu rectangle on the foreground game's client DC, once per opening.</summary>
internal static class MenuBackdrop
{
    // The reference blurs at one eighth of the 390 DIP panel resolution.
    private const int Side = 49;
    private const int Stride = 4 * Side;

    internal static unsafe ImageBrush? Sample(nint game, Rect region)
    {
        var owner = new HWND(game);
        if (owner.IsNull || PInvoke.GetForegroundWindow() != owner || !PInvoke.GetClientRect(owner, out var client) ||
            !((Rect)client).Contains(region) || region.Width <= 0 || region.Height <= 0) return null;

        var source = PInvoke.GetDC(owner);
        if (source.IsNull) return null;
        var target = PInvoke.CreateCompatibleDC(source);
        HBITMAP bitmap = default;
        try
        {
            if (target.IsNull) return null;
            var info = new BITMAPINFO
            {
                bmiHeader = new()
                {
                    biSize = (uint)sizeof(BITMAPINFOHEADER), biWidth = Side, biHeight = -Side,
                    biPlanes = 1, biBitCount = 32
                }
            };
            void* bits;
            bitmap = PInvoke.CreateDIBSection(source, &info, DIB_USAGE.DIB_RGB_COLORS, &bits, default, 0);
            if (bitmap.IsNull || bits == null || PInvoke.SelectObject(target, bitmap).IsNull) return null;
            PInvoke.SetStretchBltMode(target, STRETCH_BLT_MODE.HALFTONE);
            if (!PInvoke.StretchBlt(target, 0, 0, Side, Side, source, region.X, region.Y, region.Width, region.Height,
                    ROP_CODE.SRCCOPY) || !PInvoke.GdiFlush() || PInvoke.GetForegroundWindow() != owner) return null;

            var pixels = new Span<byte>(bits, Stride * Side);
            if (pixels.IndexOfAnyExcept((byte)0) < 0) return null;
            // Two separable passes approximate the soft wallpaper through the tinted material.
            Span<byte> scratch = stackalloc byte[Stride * Side];
            for (int pass = 0; pass < 2; pass++)
            {
                Blur(pixels, scratch);
                Blur(scratch, pixels);
            }
            var image = BitmapSource.Create(Side, Side, 96, 96, PixelFormats.Bgr32, null, (nint)bits, pixels.Length, Stride);
            image.Freeze();
            var brush = new ImageBrush(image) { Stretch = Stretch.Fill };
            brush.Freeze();
            return brush;
        }
        catch (System.Runtime.InteropServices.COMException) { return null; }
        finally
        {
            if (!target.IsNull) PInvoke.DeleteDC(target);
            if (!bitmap.IsNull) PInvoke.DeleteObject(bitmap);
            PInvoke.ReleaseDC(owner, source);
        }
    }

    // Transpose on write so the same sliding sum handles both axes with contiguous reads.
    private static void Blur(ReadOnlySpan<byte> source, Span<byte> result)
    {
        const int radius = 4, width = 2 * radius + 1;
        for (int row = 0; row < Side; row++)
        for (int channel = 0; channel < 3; channel++)
        {
            int start = row * Stride + channel;
            int sum = source[start] * (radius + 1);
            for (int i = 1; i <= radius; i++) sum += source[start + 4 * i];
            for (int x = 0; x < Side; x++)
            {
                result[x * Stride + row * 4 + channel] = (byte)((sum + radius) / width);
                sum += source[start + 4 * Math.Min(Side - 1, x + radius + 1)]
                    - source[start + 4 * Math.Max(0, x - radius)];
            }
        }
    }
}
