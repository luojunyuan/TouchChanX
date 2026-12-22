using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using R3;
using TouchChan.ViewModels;
using Windows.Win32;
using Windows.Win32.UI.WindowsAndMessaging;

namespace TouchChan.Views;

internal sealed class GameIcon : Image
{
    public GameIcon()
    {
        this.Event().DataContextChanged
            .Select(context => (context as GameEntryViewModel)?.Path)
            .DistinctUntilChanged()
            .SelectAwait(async (file, token) => file == null ? null : await Task.Run(() => Load(file), token),
                AwaitOperation.Switch)
            .Subscribe(icon => Source = icon);
    }

    private static BitmapSource? Load(string file)
    {
        Span<HICON> icons = stackalloc HICON[1];
        if (PInvoke.PrivateExtractIcons(file, 0, 96, 96, icons, 0) != 1 || icons[0].IsNull)
            return null;
        try
        {
            var image = Imaging.CreateBitmapSourceFromHIcon(icons[0], Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            image.Freeze();
            return image;
        }
        catch (Exception ex) when (ex is COMException or ArgumentException or NotSupportedException)
        {
            return null;
        }
        finally { PInvoke.DestroyIcon(icons[0]); }
    }
}
