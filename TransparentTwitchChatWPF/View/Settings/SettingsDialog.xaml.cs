using System.IO;
using System.Windows;
using System.Windows.Controls;
using TransparentTwitchChatWPF.Twitch;

namespace TransparentTwitchChatWPF.View.Settings;

/// <summary>
/// What the settings window needs the main window for. Set these before showing it.
/// </summary>
public class SettingsDialogActions
{
    public Func<Window, Task> CheckForUpdates { get; set; }
    public Action RestoreChatFiles { get; set; }
    public Action OpenSettingsFolder { get; set; }

    /// <summary>See FiltersPage.</summary>
    public Func<string, Task<string>> FindPatternProblem { get; set; }
}

/// <summary>
/// The settings window. All pages edit one SettingsDraft. Save writes it, and anything else throws it away.
/// </summary>
public partial class SettingsDialog : Window
{
    private record SidebarItem(string Title, string Icon, UserControl Page);

    private readonly SettingsDraft _draft;
    private readonly ChatPage _chatPage;
    private readonly AppearancePage _appearancePage;
    private readonly FiltersPage _filtersPage;
    private readonly OverlayPage _overlayPage;
    private readonly SoundsPage _soundsPage;
    private bool _isClosed;

    public SettingsDialogActions Actions { get; } = new();

    public SettingsDialog(TwitchAccount twitchAccount, WidgetSettingsPage widgetPage)
    {
        InitializeComponent();
        FitOnScreen();

        _draft = new SettingsDraft(App.Settings);
        _chatPage = new ChatPage(_draft, twitchAccount);
        _appearancePage = new AppearancePage(_draft);
        _filtersPage = new FiltersPage(_draft, pattern => Actions.FindPatternProblem(pattern));
        _overlayPage = new OverlayPage(_draft);
        _soundsPage = new SoundsPage(_draft);

        // Icons are from Segoe MDL2 Assets, which comes with Windows 10 and 11.
        Sidebar.ItemsSource = new[]
        {
            new SidebarItem("Chat", "\uE8BD", _chatPage),
            new SidebarItem("Appearance", "\uE790", _appearancePage),
            new SidebarItem("Filters", "\uE71C", _filtersPage),
            new SidebarItem("Overlay", "\uE7F4", _overlayPage),
            new SidebarItem("Sounds", "\uE767", _soundsPage),
            new SidebarItem("Widgets", "\uE74C", widgetPage),
            new SidebarItem("App", "\uE713", new AppPage(_draft, Actions))
        };
        Sidebar.SelectedIndex = 0;
    }

    private void Sidebar_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        PageHost.Content = (Sidebar.SelectedItem as SidebarItem)?.Page;
    }

    public void ShowOverlayPage() => ShowPage(_overlayPage);

    private void ShowPage(UserControl page)
    {
        Sidebar.SelectedItem = Sidebar.Items.Cast<SidebarItem>().First(item => item.Page == page);
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        // Leaves the box being edited, so what was typed there counts. Pressing Enter doesn't do that by itself.
        SaveButton.Focus();
        SaveButton.IsEnabled = false;

        try
        {
            if (!await TrySaveAsync() || _isClosed) return;
            DialogResult = true;
        }
        finally
        {
            SaveButton.IsEnabled = true;
        }
    }

    private async Task<bool> TrySaveAsync()
    {
        _filtersPage.AddTypedNames();

        if (!await _filtersPage.CheckBlockedWordsAsync())
        {
            ShowPage(_filtersPage);
            MessageBox.Show(this, "The blocked words can't be used the way they're written. Correct them or clear the box, then save again.",
                "Blocked words", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        if (!await _appearancePage.CollectAsync() && !_isClosed)
        {
            var answer = MessageBox.Show(this, "The Appearance page didn't respond, so changes made there can't be saved.\n\nSave everything else?",
                "Appearance", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (answer != MessageBoxResult.Yes) return false;
        }

        if (_isClosed) return false; // Canceled while waiting

        try
        {
            _draft.Save();
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, $"The settings file couldn't be written, so your changes will be lost when the app closes.\n\n{ex.Message}",
                "Settings", MessageBoxButton.OK, MessageBoxImage.Error);
            return true; // They do apply to the running app.
        }
    }

    private void FitOnScreen()
    {
        // At high display scaling the screen can be smaller than the window's normal size.
        Rect screen = SystemParameters.WorkArea;
        MinWidth = Math.Min(MinWidth, screen.Width);
        MinHeight = Math.Min(MinHeight, screen.Height);
        Width = Math.Min(Width, screen.Width);
        Height = Math.Min(Height, screen.Height);
    }

    private void Window_Closed(object sender, EventArgs e)
    {
        _isClosed = true;
        _chatPage.Close();
        _appearancePage.Close();
        _soundsPage.Close();
    }
}
