using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using Avaron.UI.Xaml.Controls;
using Microsoft.Win32;
using R3;
using TouchChan.ViewModels;

namespace TouchChan.Views;

internal sealed class UserDialogs(Window owner) : IUserDialogs
{
    public string[] PickGames()
    {
        var picker = new OpenFileDialog { Filter = "*.exe, *.lnk|*.exe;*.lnk", Multiselect = true, DereferenceLinks = false };
        return picker.ShowDialog(owner) == true ? picker.FileNames : [];
    }

    public string? PickExecutable()
    {
        var picker = new OpenFileDialog { Filter = "*.exe|*.exe", CheckFileExists = true };
        return picker.ShowDialog(owner) == true ? picker.FileName : null;
    }

    public async Task<string?> RenameGameAsync(string name)
    {
        var editor = new TextBox { Text = name, MaxLength = 80, Margin = new Thickness(0, 6, 0, 0) };
        AutomationProperties.SetName(editor, Strings.HomeDisplayNameHeader);
        var dialog = new ContentDialog
        {
            Title = Strings.HomeRenameTitle,
            Content = new StackPanel
            {
                MinWidth = 270,
                Children = { new TextBlock { Text = Strings.HomeDisplayNameHeader }, editor }
            },
            PrimaryButtonText = Strings.Save,
            SecondaryButtonText = Strings.Cancel,
            DefaultButton = ContentDialogButton.Primary,
        };
        using var opened = dialog.Event().Opened.Take(1).Subscribe(_ => editor.SelectAll());
        return await dialog.ShowAsync(owner) == ContentDialogResult.Primary ? editor.Text : null;
    }

    public async Task<string?> PickTestGameAsync(ExternalLauncherTestViewModel model)
    {
        var dialog = new ExternalLauncherTestDialog { DataContext = model };
        return await dialog.ShowAsync(owner) == ContentDialogResult.Primary ? model.TestGamePath.Value : null;
    }

    public Task ShowMessageAsync(string title, string message) => new ContentDialog
    {
        Title = title,
        Content = message,
        CloseButtonText = Strings.Confirm,
    }.ShowAsync(owner);
}

