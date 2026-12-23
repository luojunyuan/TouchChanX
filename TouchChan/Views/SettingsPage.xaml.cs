using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using R3;
using TouchChan.ViewModels;

namespace TouchChan.Views;

public partial class SettingsPage : UserControl
{
    public SettingsPage()
    {
        InitializeComponent();
        var contexts = this.Event().DataContextChanged;
        contexts
            .Select(context => context is SettingsPageViewModel settings
                ? settings.IsAboutOpen : Observable.Empty<bool>())
            .Switch()
            .Subscribe(ShowPage);

        contexts.Select(context => context is SettingsPageViewModel model
                ? model.ShowDotSettings.Where(show => show).Select(_ => model)
                : Observable.Empty<SettingsPageViewModel>())
            .Switch().Subscribe(model =>
            {
                model.ShowDotSettings.Value = false;
                TouchOptions.IsExpanded = true;
                Dispatcher.BeginInvoke(() => TouchOptions.BringIntoView(new Rect(0, 0, 1, 240)),
                    System.Windows.Threading.DispatcherPriority.Loaded);
            });
    }

    private void ShowPage(bool about)
    {
        if (about == (AboutDetails.Visibility == Visibility.Visible)) return;

        // Keeping the settings view alive preserves the expander, draft and scroll position.
        SettingsList.Visibility = about ? Visibility.Hidden : Visibility.Visible;
        ParentCrumb.Visibility = AboutDetails.Visibility = about ? Visibility.Visible : Visibility.Collapsed;
        Heading.Text = about ? Strings.MainNavAbout : Strings.SettingsTitle;
        if (about)
        {
            AboutDetails.ScrollToTop();
            SettingsLink.Focus();
        }
        else
        {
            AboutCard.Focus();
        }

        if (!SystemParameters.ClientAreaAnimation) return;
        var page = about ? AboutDetails : SettingsList;
        var offset = new TranslateTransform();
        page.RenderTransform = offset;
        var duration = TimeSpan.FromMilliseconds(160);
        offset.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(about ? 12 : -12, 0, duration)
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
            FillBehavior = FillBehavior.Stop
        });
        page.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, duration) { FillBehavior = FillBehavior.Stop });
    }
}
