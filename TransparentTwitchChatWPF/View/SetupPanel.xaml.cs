using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using TransparentTwitchChatWPF.View.Settings;

namespace TransparentTwitchChatWPF.View;

/// <summary>
/// Takes the place of the chat while there's no chat to show, which is what someone sees when they first start the app.
/// </summary>
public partial class SetupPanel : UserControl
{
    /// <summary>The user entered a usable channel name.</summary>
    public event Action<string> ChannelEntered;

    /// <summary>The user wants to show something other than a Twitch channel.</summary>
    public event Action OtherPageRequested;

    public SetupPanel()
    {
        InitializeComponent();
    }

    /// <summary>
    /// Returns what's wrong with a channel name, or null if it can be used. This can't tell if the channel exists.
    /// </summary>
    public static string FindChannelProblem(string channel)
    {
        if (string.IsNullOrEmpty(channel))
            return "Enter the name of a Twitch channel.";

        if (!Regex.IsMatch(channel, @"\A[a-zA-Z0-9_]{1,25}\z"))
            return "Use the name from the channel's address: twitch.tv/name";

        return null;
    }

    private void ShowChat_Click(object sender, RoutedEventArgs e)
    {
        string channel = SettingsDraft.CleanChannel(ChannelBox.Text);
        string problem = FindChannelProblem(channel);
        ShowProblem(problem);

        if (problem == null)
            ChannelEntered?.Invoke(channel);
        else
            ChannelBox.Focus();
    }

    private void ChannelBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        e.Handled = true;
        ShowChat_Click(sender, e);
    }

    private void ChannelBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        ShowProblem(null);
    }

    private void OtherPage_Click(object sender, RoutedEventArgs e)
    {
        OtherPageRequested?.Invoke();
    }

    private void ShowProblem(string problem)
    {
        ProblemText.Text = problem ?? string.Empty;
        ProblemText.Visibility = problem == null ? Visibility.Collapsed : Visibility.Visible;
    }

    private void SetupPanel_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        // The box can't take the focus until it's on screen.
        if (IsVisible)
            Dispatcher.BeginInvoke(DispatcherPriority.Input, () => ChannelBox.Focus());
    }
}
