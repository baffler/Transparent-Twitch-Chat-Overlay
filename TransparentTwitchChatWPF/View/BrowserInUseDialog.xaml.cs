using System.Windows;

namespace TransparentTwitchChatWPF.View;

/// <summary>
/// Asks the user to close the other copy of the app that keeps the browser from starting.
/// The result is true to try again. Anything else means exit.
/// </summary>
public partial class BrowserInUseDialog : Window
{
    public BrowserInUseDialog()
    {
        InitializeComponent();
    }

    private void TryAgain_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
    }
}
