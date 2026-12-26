using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace TransparentTwitchChatWPF.View;

/// <summary>
/// Explains how to use the overlay, below the chat. When the borders get hidden from here,
/// it changes to a short reminder of how to get them back.
/// </summary>
public partial class TipsBar : UserControl
{
    public event Action CloseRequested;
    public event Action HideBordersRequested;
    public event Action PickHotkeyRequested;

    public bool IsShowingTips => Visibility == Visibility.Visible && Tips.Visibility == Visibility.Visible;

    public TipsBar()
    {
        InitializeComponent();
    }

    public void ShowTips()
    {
        TimeLeftScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        Show(Tips);
    }

    /// <summary>
    /// Shows the reminder. The caller has to hide it when the time is over.
    /// </summary>
    public void ShowReminder(TimeSpan time)
    {
        var runOut = new DoubleAnimation(1, 0, time);
        // Redrawing a transparent window is expensive, and there's a game running.
        Timeline.SetDesiredFrameRate(runOut, 10);
        TimeLeftScale.BeginAnimation(ScaleTransform.ScaleXProperty, runOut);
        Show(Reminder);
    }

    /// <summary>
    /// Sets which ways to get the borders back work right now.
    /// </summary>
    /// <param name="hotkey">The hotkey that shows and hides the borders, or null if there is none.</param>
    /// <param name="hotkeyWorks">False if Windows refused the hotkey, because another app has it.</param>
    /// <param name="canStartAgain">False if starting the app again opens a second copy.</param>
    public void SetWaysBack(Hotkey hotkey, bool hotkeyWorks, bool canStartAgain)
    {
        string[] keys = hotkey?.ToString().Split(" + ") ?? [];
        HotkeyKeys.ItemsSource = keys;
        ReminderKeys.ItemsSource = keys;
        HotkeyProblemText.Text = hotkey == null ? "No hotkey to show them again" : $"{string.Join("+", keys)} is taken";

        HotkeyInfo.Visibility = ShowIf(hotkeyWorks);
        HotkeyProblem.Visibility = ShowIf(!hotkeyWorks);
        ReminderHotkey.Visibility = ShowIf(hotkeyWorks);
        // Only needed when there's no hotkey. Two ways back are enough to remember.
        ReminderStartAgain.Visibility = ShowIf(!hotkeyWorks && canStartAgain);
    }

    private void Show(UIElement content)
    {
        Tips.Visibility = ShowIf(content == Tips);
        Reminder.Visibility = ShowIf(content == Reminder);
        Visibility = Visibility.Visible;
    }

    private static Visibility ShowIf(bool condition) => condition ? Visibility.Visible : Visibility.Collapsed;

    private void Close_Click(object sender, RoutedEventArgs e) => CloseRequested?.Invoke();

    private void HideBorders_Click(object sender, RoutedEventArgs e) => HideBordersRequested?.Invoke();

    private void PickHotkey_Click(object sender, RoutedEventArgs e) => PickHotkeyRequested?.Invoke();
}
