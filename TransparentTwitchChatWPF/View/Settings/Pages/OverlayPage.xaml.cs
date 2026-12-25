using System.Windows.Controls;
using System.Windows.Navigation;
using TransparentTwitchChatWPF.Utils;

namespace TransparentTwitchChatWPF.View.Settings;

/// <summary>
/// The chat window itself: size, background, taskbar and hotkeys.
/// </summary>
public partial class OverlayPage : UserControl
{
    public OverlayPage(SettingsDraft draft)
    {
        InitializeComponent();
        DataContext = draft;
    }

    private void Hyperlink_RequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        ShellHelper.OpenUrl(e.Uri.AbsoluteUri);
        e.Handled = true;
    }
}
