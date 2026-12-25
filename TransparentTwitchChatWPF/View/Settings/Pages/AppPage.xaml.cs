using System.Windows;
using System.Windows.Controls;
using System.Windows.Navigation;
using TransparentTwitchChatWPF.Utils;

namespace TransparentTwitchChatWPF.View.Settings;

/// <summary>
/// Updates, files and information about the app.
/// </summary>
public partial class AppPage : UserControl
{
    private readonly SettingsDraft _draft;
    private readonly SettingsDialogActions _actions;

    public AppPage(SettingsDraft draft, SettingsDialogActions actions)
    {
        InitializeComponent();
        DataContext = _draft = draft;
        _actions = actions;
        AboutRow.Note = $"Version {AppInfo.Version}{(AppInfo.IsPortable ? " (portable)" : string.Empty)}";
    }

    private async void CheckNow_Click(object sender, RoutedEventArgs e)
    {
        CheckNowButton.IsEnabled = false;
        await _actions.CheckForUpdates(Window.GetWindow(this));
        CheckNowButton.IsEnabled = true;
        _draft.RefreshCheckForUpdates();
    }

    private void Restore_Click(object sender, RoutedEventArgs e)
    {
        var answer = MessageBox.Show(Window.GetWindow(this),
            "This replaces all NativeChat files with the ones that came with the app.\n\n" +
            "If you edited those files yourself, your edits will be lost. Your settings are kept.\n\nContinue?",
            "Restore chat files",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (answer == MessageBoxResult.Yes)
            _actions.RestoreChatFiles();
    }

    private void OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        _actions.OpenSettingsFolder();
    }

    private void Hyperlink_RequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        ShellHelper.OpenUrl(e.Uri.AbsoluteUri);
        e.Handled = true;
    }
}
