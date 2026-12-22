using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using TouchChan.Splash;

namespace TouchChan.Services;

/// <summary>Load the logo only after the launcher has ruled out attaching to a running game.</summary>
internal sealed class GameSplash(nint library) : IDisposable
{
    private static readonly Uri Logo = new("/TouchChan;component/Images/StoreLogo.png", UriKind.Relative);
    private ISplashScreen? _splash;

    public void Show()
    {
        try
        {
            using var stream = System.Windows.Application.GetResourceStream(Logo).Stream;
            _splash = SplashScreen.Create(stream, new DispatcherSynchronizationContext(), library, Strings.Starting);
            _splash.Show();
        }
        catch (Exception ex) when (ex is IOException or ExternalException or ArgumentException or InvalidOperationException)
        {
            Dispose();
            Debug.WriteLine(ex);
        }
    }

    public void Dispose()
    {
        _splash?.Dispose();
        _splash = null;
    }
}
