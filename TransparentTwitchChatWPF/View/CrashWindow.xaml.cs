using System.Runtime.InteropServices;
using System.Windows;
using TransparentTwitchChatWPF.Utils;

namespace TransparentTwitchChatWPF.View;

/// <summary>
/// Tells the user why the app has to close, and helps them report it.
/// </summary>
public partial class CrashWindow : Window
{
    private static readonly object _showLock = new object();
    private static bool _wasShown;

    private readonly CrashReport _report;

    public CrashWindow(CrashReport report)
    {
        InitializeComponent();

        _report = report;
        ReasonText.Text = report.Reason;
        DetailsText.Text = report.Details;
    }

    /// <summary>
    /// Shows the crash and waits until the user closes the window. Works from any thread.
    /// </summary>
    public static void ShowAndWait(Exception exception)
    {
        // The app ends when the first crash is done, so others have to wait for it too. Only the first one is shown.
        lock (_showLock)
        {
            if (_wasShown)
                return;
            _wasShown = true;

            HideStuckWindows();

            // The thread that crashed may not be able to show a window any more, so this gets its own.
            var thread = new Thread(() =>
            {
                try
                {
                    new CrashWindow(new CrashReport(exception)).ShowDialog();
                }
                catch (Exception windowException)
                {
                    MessageBox.Show($"{exception}\n\nThe crash window didn't work either:\n{windowException}",
                        "Transparent Twitch Chat Overlay crashed (press Ctrl+C to copy this)", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
        }
    }

    /// <summary>
    /// The app's own windows can't respond while their thread waits. The overlay would be frozen on top of everything.
    /// </summary>
    private static void HideStuckWindows()
    {
        try
        {
            if (Application.Current?.Dispatcher.CheckAccess() != true)
                return;

            foreach (Window window in Application.Current.Windows)
                window.Hide();
        }
        catch (Exception)
        {
            // Showing the crash matters more.
        }
    }

    private void DetailsToggle_Changed(object sender, RoutedEventArgs e)
    {
        double oldHeight = ActualHeight;
        DetailsPanel.Visibility = DetailsToggle.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        UpdateLayout();

        // Grow in both directions, so the buttons stay on a small screen.
        Top -= (ActualHeight - oldHeight) / 2;
    }

    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(_report.Details);
            CopyButton.Content = "Copied";
        }
        catch (ExternalException)
        {
            // Another program is using the clipboard. Select the text so it's easy to try by hand.
            DetailsToggle.IsChecked = true;
            DetailsText.Focus();
            DetailsText.SelectAll();
            CopyButton.Content = "Press Ctrl+C";
        }
    }

    private void Report_Click(object sender, RoutedEventArgs e)
    {
        // Don't cover the browser.
        Topmost = false;
        ShellHelper.OpenUrl(_report.IssueUrl);
    }
}
