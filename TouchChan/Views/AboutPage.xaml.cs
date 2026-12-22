using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using R3;

namespace TouchChan.Views;

public partial class AboutPage : UserControl
{
    public AboutPage()
    {
        InitializeComponent();
        CopyButton.Event().Click.SubscribeAwait((_, _) => CopyGroupNumber(), AwaitOperation.Drop);
    }

    private async ValueTask CopyGroupNumber()
    {
        try
        {
            Clipboard.SetText(Strings.QqGroupNumber);
            ((Storyboard)Resources["CopyQqGroupSuccessAnimation"]).Begin(this);
        }
        catch (ExternalException)
        {
            await new UserDialogs(Window.GetWindow(this)).ShowMessageAsync(Strings.AboutQqHeader, Strings.ClipboardFailed);
        }
    }
}
