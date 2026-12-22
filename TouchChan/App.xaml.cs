using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using R3;
using TouchChan.Models;
using TouchChan.Services;

namespace TouchChan;

public partial class App : Application
{
    private readonly string _signal;
    private readonly Func<MainWindow> _createWindow;
    private readonly string[]? _arguments;
    private SingleInstance? _instance;
    private IDisposable? _activation;

    public App() : this("TouchChan", () => new MainWindow()) { }

    internal App(string signal, Func<MainWindow> createWindow, string[]? arguments = null)
    {
        (_signal, _createWindow, _arguments) = (signal, createWindow, arguments);
        var culture = InterfaceCulture(CultureInfo.CurrentCulture);
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.CurrentUICulture = culture;

        // WPF otherwise shapes Han characters with its en-US default, independently of .resx selection.
        var language = XmlLanguage.GetLanguage(culture.IetfLanguageTag);
        FrameworkElement.LanguageProperty.OverrideMetadata(typeof(FrameworkElement), new FrameworkPropertyMetadata(language));
        TextFont = new FontFamily(culture.Name switch
        {
            "zh-CN" => "Segoe UI Variable Text, Segoe UI, Microsoft YaHei UI",
            "ja-JP" => "Segoe UI Variable Text, Segoe UI, Yu Gothic UI",
            _ => "Segoe UI Variable Text, Segoe UI"
        });
    }

    public static FontFamily TextFont { get; private set; } = SystemFonts.MessageFontFamily;

    internal static CultureInfo InterfaceCulture(CultureInfo region) =>
        CultureInfo.GetCultureInfo(region.TwoLetterISOLanguageName switch
        {
            "zh" => "zh-CN",
            "ja" => "ja-JP",
            _ => "en-US"
        });

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        string? path;
        try
        {
            path = StartupRequest.GamePath(_arguments ?? e.Args);
            _instance = new(_signal);
            if (!_instance.IsPrimary)
            {
                _instance.Forward(path);
                Shutdown();
                return;
            }
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or TimeoutException or UnauthorizedAccessException)
        {
            MessageBox.Show(ex.Message, Strings.HomeLaunchFailedTitle, MessageBoxButton.OK, MessageBoxImage.Warning);
            Shutdown(1);
            return;
        }

        var window = _createWindow();
        MainWindow = window;
        if (path == null) window.Show();
        else new WindowInteropHelper(window).EnsureHandle();

        // Keep library activation responsive even while another game is starting.
        var requests = _instance.ActivationRequested
            .ObserveOn(new DispatcherSynchronizationContext(Dispatcher))
            .Share();
        var games = requests.WhereNotNull();
        if (path != null) games = games.Prepend(path);
        _activation = Disposable.Combine(
            requests.Where(request => request == null).Subscribe(_ => window.Reveal()),
            games.SubscribeAwait((game, token) => window.OpenGameAsync(game, token), AwaitOperation.Sequential));
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _activation?.Dispose();
        _instance?.Dispose();
        base.OnExit(e);
    }
}
