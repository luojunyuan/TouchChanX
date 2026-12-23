using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using R3;
using Point = System.Drawing.Point;
using WpfInput = System.Windows.Input;

namespace TouchChan.Tests;

internal static class Program
{
    internal static readonly string Self = Environment.ProcessPath!;
    internal static string HeartbeatName(uint pid) => $@"Local\TouchChan.Tests.Heartbeat.{pid}";

    internal static void Check(bool pass, string name)
    {
        if (!pass) throw new InvalidOperationException(name);
        Console.WriteLine($"PASS {name}");
    }

    private sealed class Probe : Border
    {
        public Probe() => Background = Brushes.Transparent;
        protected override void OnTouchUp(WpfInput.TouchEventArgs e)
        {
            var host = Window.GetWindow(this);
            host.Activate();
            host.Title = "touched";
            e.Handled = true;
        }
        protected override void OnMouseLeftButtonUp(WpfInput.MouseButtonEventArgs e)
        {
            Window.GetWindow(this).Activate();
            Window.GetWindow(this).Title = "clicked";
        }
    }

    internal static Process StartSecondInstance(string signal) => Process.Start(new ProcessStartInfo(Self)
    {
        UseShellExecute = false,
        CreateNoWindow = true,
        ArgumentList = { "--show", signal }
    })!;

    private static void Logic()
    {
        OverlayTests.Run(Check);
        LibraryTests.Run(Check);
        var results = new List<TouchAction>();
        var contacts = new ContactTracker(p => p.X >= 0, (a, _) => results.Add(a));
        void Sample(int count, int delta = 0, int x = 100)
        {
            var frame = Enumerable.Range(0, count).Select(i => new RawPoint(i, true, new(x + 70 * i, 300))).ToArray();
            contacts.Update(frame);
            if (delta != 0)
            {
                frame = [.. frame.Select(p => p with { Point = new(p.Point.X, p.Point.Y + delta) })];
                contacts.Update(frame);
            }
            contacts.Update([.. frame.Select(p => p with { IsTip = false })]);
        }
        Sample(1); Sample(2); Sample(3); Sample(2, -120); Sample(2, 120); Sample(2, 0, -1); Sample(1, 120);
        Check(results.SequenceEqual([TouchAction.Tap, TouchAction.RightClick, TouchAction.Space, TouchAction.ScrollUp, TouchAction.ScrollDown]), "touch classification and rejection");
        contacts.Update([new(1, true, new(4, 5))]);
        contacts.Update([new(1, false, new(-2, 5))]);
        contacts.Update([new(1, true, new(4, 5)), new(2, true, new(38, 5))]);
        contacts.Update([new(1, true, new(-2, 5)), new(2, true, new(38, 5))]);
        contacts.Update([new(1, false, new(4, 5)), new(2, false, new(38, 5))]);
        Check(results.Count == 5 && !contacts.Tracking, "reject when a finger leaves the client");
        var display = new TouchScreenCoordinateMapper(1920, 1080, TouchScreenOrientation.Angle0, -1920, 100);
        Check(display.Map(500, 500, 1000, 1000) == new Point(-960, 640) &&
              display.Map(1000, 1000, 1000, 1000) == new Point(-1, 1179), "negative origin and clamping");
        var rotated = display with { Orientation = TouchScreenOrientation.Angle90 };
        Check(rotated.Map(250, 750, 1000, 1000) == new Point(-1440, 370) &&
              (rotated with { Orientation = TouchScreenOrientation.Angle270 }).Map(250, 750, 1000, 1000) == new Point(-480, 910),
              "portrait orientations");
        Check(Strings.ResourceManager.GetString("Tools", new CultureInfo("zh-CN")) == "游戏工具" &&
            Strings.ResourceManager.GetString("HomeTitle", new CultureInfo("ja-JP")) == "ゲームライブラリ", "localized resources");
        Check(App.InterfaceCulture(new("zh-SG")).Name == "zh-CN" &&
              App.InterfaceCulture(new("ja-JP")).Name == "ja-JP" &&
              App.InterfaceCulture(new("fr-FR")).Name == "en-US", "regional language with English fallback");
    }

    [STAThread]
    public static int Main(string[] args)
    {
        if (args is ["--relay", var path] && path == Self)
        {
            using var child = Process.Start(new ProcessStartInfo(Self) { UseShellExecute = false, CreateNoWindow = true, ArgumentList = { "--fixture" } });
            return child == null ? 1 : 0;
        }
        if (args is ["--fixture"] or ["--cover", _])
        {
            var app = new Application();
            var win = new Window
            {
                Title = "TouchChan test surface",
                Width = 398,
                Height = 410,
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = 12,
                Top = 45,
                Background = new SolidColorBrush(Color.FromRgb(24, 126, 162))
            };
            // Like Explorer, the foreground process starts the second instance in response to a click.
            win.Content = args is ["--cover", var showSignal] ? new Button
            {
                Content = "Open TouchChan again",
                Command = new ReactiveCommand(_ =>
                {
                    if (!win.IsActive) return;
                    using var second = StartSecondInstance(showSignal);
                })
            } : new Probe();
            using var heartbeat = new EventWaitHandle(false, EventResetMode.AutoReset, HeartbeatName((uint)Environment.ProcessId));
            using var ticks = Observable.Interval(TimeSpan.FromMilliseconds(40))
                .ObserveOn(new DispatcherSynchronizationContext(win.Dispatcher))
                .Subscribe(_ => heartbeat.Set());
            using var timeout = Observable.Timer(TimeSpan.FromSeconds(35))
                .ObserveOn(new DispatcherSynchronizationContext(win.Dispatcher))
                .Subscribe(_ => win.Close());
            return app.Run(win);
        }
        if (args is ["--show", var id, .. var forwarded])
        {
            var secondary = new App(id, () => throw new InvalidOperationException("Second main window"), forwarded);
            secondary.InitializeComponent();
            return secondary.Run();
        }
        if (args.Length > 0)
            CultureInfo.CurrentUICulture = App.InterfaceCulture(new(Environment.GetEnvironmentVariable("TOUCHCHAN_TEST_LANGUAGE") ?? "zh-CN"));
        Logic();
        if (args is not ["--ui" or "--visual" or "--activity" or "--reveal" or "--direct", var folder]) return 0;
        bool visual = args[0] == "--visual";
        var fileName = Path.Combine(folder, "test-settings.json");
        Directory.CreateDirectory(folder);
        CultureInfo.CurrentCulture = new(Environment.GetEnvironmentVariable("TOUCHCHAN_TEST_LANGUAGE") ?? "zh-CN");
        var signal = "TouchChan.Test." + Guid.NewGuid().ToString("N");
        var setup = new AppSettings
        {
            Games = [new GameEntry(Self,"TouchChan Test") { Arguments = "--fixture" },
                ..new[] {"notepad","taskmgr","charmap","magnify","calc","mstsc","winver","mmc","cmd","cleanmgr","narrator","osk"}
                    .Select(n => new GameEntry(Path.Combine(Environment.SystemDirectory,n+".exe"), n))],
            Tools = new(true, true, true)
        };
        if (args[0] == "--activity")
            setup = setup with { Games = [setup.Games[0], new(Path.Combine(folder, Path.GetFileName(Self)), "Same file name")] };
        if (args[0] == "--reveal") setup = new AppSettings();
        string[] startup = [];
        if (args[0] == "--direct")
        {
            var game = Path.Combine(AppContext.BaseDirectory, $"TouchChan 直接启动 {Guid.NewGuid():N}.exe");
            File.Copy(Self, game);
            startup = [game];
            setup = setup with { Games = [setup.Games[1], new GameEntry(game, "Direct") { Arguments = "--fixture" }] };
        }
        setup.Save(fileName);
        var host = new App(signal, () => new MainWindow(fileName)
        {
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = -19200,
            Top = -19200,
            Width = 1080,
            Height = 738,
            ShowActivated = false
        }, startup);
        host.InitializeComponent();
        if (visual) host.ThemeMode = ThemeMode.Light;

        int result = 1;
        host.Dispatcher.BeginInvoke(async () =>
        {
            try
            {
                var tests = new DesktopTests(host, signal, folder, fileName);
                switch (args[0])
                {
                    case "--direct": await tests.Direct(startup.Single()); break;
                    case "--reveal": await tests.Reveal(); break;
                    case "--activity": await tests.Activity(); break;
                    case "--visual": await tests.Library(visual); break;
                    case "--ui":
                        await tests.Library(visual);
                        await tests.Overlays();
                        break;
                }
                result = 0;
            }
            catch (Exception ex) { Console.Error.WriteLine(ex); }
            finally { host.Shutdown(); }
        }, DispatcherPriority.ApplicationIdle);
        try { host.Run(); }
        finally { if (startup.Length == 1) File.Delete(startup[0]); }
        return result;
    }
}
