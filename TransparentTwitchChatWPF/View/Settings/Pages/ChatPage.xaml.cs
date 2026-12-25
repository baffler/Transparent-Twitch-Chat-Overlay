using System.Windows;
using System.Windows.Controls;
using TransparentTwitchChatWPF.Twitch;

namespace TransparentTwitchChatWPF.View.Settings;

/// <summary>
/// What to show in the overlay, and the Twitch login.
/// </summary>
public partial class ChatPage : UserControl
{
    private readonly TwitchAccount _account;

    public ChatPage(SettingsDraft draft, TwitchAccount account)
    {
        InitializeComponent();
        DataContext = draft;
        _account = account;
        _account.Changed += ShowAccount;
        ShowAccount();
        _ = _account.CheckAsync();
    }

    /// <summary>The account object lives as long as the app and would keep this page alive.</summary>
    public void Close()
    {
        _account.Changed -= ShowAccount;
    }

    private void ShowAccount()
    {
        AccountRow.Note = _account.Status;
        bool hasLogin = _account.State is TwitchAccountState.Connected or TwitchAccountState.Expired
            or TwitchAccountState.Checking or TwitchAccountState.CouldNotCheck;
        bool needsLogin = _account.State is TwitchAccountState.NotConnected or TwitchAccountState.Expired
            or TwitchAccountState.Connecting;

        ConnectButton.Visibility = needsLogin ? Visibility.Visible : Visibility.Collapsed;
        ConnectButton.IsEnabled = _account.State != TwitchAccountState.Connecting;
        DisconnectButton.Visibility = hasLogin ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void Connect_Click(object sender, RoutedEventArgs e)
    {
        await _account.ConnectAsync();
    }

    private async void Disconnect_Click(object sender, RoutedEventArgs e)
    {
        await _account.DisconnectAsync();
    }
}
