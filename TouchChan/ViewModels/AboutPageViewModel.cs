using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using R3;

namespace TouchChan.ViewModels;

public sealed class AboutPageViewModel(IUserDialogs dialogs)
{
    public string Version => $"v{typeof(App).Assembly.GetName().Version}";
    public bool ShowQqGroup { get; } = CultureInfo.CurrentUICulture.Name is "zh-CN" or "zh-Hans-CN";

    public ReactiveCommand OpenSourceCommand => field ??= new(async (_, _) =>
    {
        try
        {
            using var browser = Process.Start(new ProcessStartInfo("https://github.com/luojunyuan/TouchChanX")
            {
                UseShellExecute = true,
            });
        }
        catch (Win32Exception)
        {
            await dialogs.ShowMessageAsync(Strings.AboutOpenSourceHeader, Strings.LinkFailed);
        }
    }, awaitOperation: AwaitOperation.Drop);
}

