using Microsoft.Extensions.Logging;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using TransparentTwitchChatWPF.View.Settings;

namespace TransparentTwitchChatWPF;

// The first-run part of the main window: asking for a channel, and the tips on how to use the overlay.
public partial class MainWindow
{
    private static readonly TimeSpan _reminderTime = TimeSpan.FromSeconds(12);

    // There's nothing to show yet, so the setup panel takes the place of the chat.
    private bool _isChatMissing = false;
    private DispatcherTimer _reminderTimer;

    private void InitializeGettingStarted()
    {
        // These two are links. A screen reader waits for a link's click to finish, and would hang until the
        // settings window closes, so open it afterwards.
        SetupPanel.OtherPageRequested += () => Dispatcher.BeginInvoke(() => ShowSettingsWindow());
        TipsBar.PickHotkeyRequested += () => Dispatcher.BeginInvoke(() => ShowSettingsWindow(showOverlayPage: true));

        SetupPanel.ChannelEntered += SaveFirstChannel;
        TipsBar.CloseRequested += CloseTips;
        TipsBar.HideBordersRequested += HideBordersForAllWindows;

        _reminderTimer = new DispatcherTimer { Interval = _reminderTime };
        _reminderTimer.Tick += (_, _) => CloseReminder();

        // In a small window the tips scroll instead of pushing their own buttons out of view.
        mainWindowGrid.SizeChanged += (_, e) => TipsBar.MaxHeight = Math.Max(0, e.NewSize.Height - AppTitleBar.ActualHeight - FooterBar.ActualHeight);
    }

    private void ShowSetup()
    {
        _isChatMissing = true;

        // The page that was there would keep running behind the panel.
        webView.CoreWebView2.Navigate("about:blank");
        UpdateRows();
    }

    /// <summary>
    /// Call this once there's a chat to show. If the user just set it up, they get the tips with it.
    /// </summary>
    private void CloseSetup()
    {
        if (_isChatMissing)
        {
            _isChatMissing = false;
            SaveShowTips(true);
        }

        // The tips stay until the user has hidden the borders or closed them, also after a restart.
        if (App.Settings.GeneralSettings.ShowTips && !_hiddenBorders)
            TipsBar.ShowTips();

        UpdateRows();
    }

    private void SaveFirstChannel(string channel)
    {
        try
        {
            SettingsDraft.SaveChannel(App.Settings, channel);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The channel does apply to the running app, so carry on.
            _logger.LogError(ex, "Could not write the settings file.");
            MessageBox.Show(this, $"The settings file couldn't be written, so you'll have to enter the channel again next time.\n\n{ex.Message}",
                "Settings", MessageBoxButton.OK, MessageBoxImage.Error);
        }

        SetupChatProvider();
    }

    private void MenuItem_HowToUse(object sender, RoutedEventArgs e)
    {
        if (!hasWebView2Runtime || webView == null) return;

        BringBackFromOverlay();
        TipsBar.ShowTips();
        UpdateRows();
    }

    private void CloseTips()
    {
        TipsBar.Visibility = Visibility.Collapsed;
        SaveShowTips(false);
        UpdateRows();
    }

    private void CloseReminder()
    {
        _reminderTimer.Stop();
        if (!TipsBar.IsShowingTips)
            TipsBar.Visibility = Visibility.Collapsed;
        UpdateRows();
    }

    private void OnBordersHidden()
    {
        if (TipsBar.IsShowingTips)
        {
            TipsBar.ShowReminder(_reminderTime);
            _reminderTimer.Start();
            SaveShowTips(false);
        }

        UpdateRows();
    }

    private void OnBordersShown()
    {
        CloseReminder();
    }

    /// <summary>
    /// The browser is drawn on top of everything else in the window, whatever its z-index.
    /// So it has to be hidden behind the setup panel, and can't reach into a row that shows something.
    /// </summary>
    private void UpdateRows()
    {
        // With the borders hidden, the panel would only be a box in front of the game that can't be clicked.
        SetupPanel.Visibility = _isChatMissing && !_hiddenBorders ? Visibility.Visible : Visibility.Collapsed;
        webView.Visibility = _isChatMissing ? Visibility.Hidden : Visibility.Visible;

        bool canUseWholeWindow = _hiddenBorders && TipsBar.Visibility != Visibility.Visible;
        webView.SetValue(Grid.RowSpanProperty, canUseWholeWindow ? 3 : 1);
    }

    private void SaveShowTips(bool value)
    {
        if (App.Settings.GeneralSettings.ShowTips == value) return;
        App.Settings.GeneralSettings.ShowTips = value;

        try
        {
            App.Settings.Persist();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Could not save whether to show the tips.");
        }
    }
}
