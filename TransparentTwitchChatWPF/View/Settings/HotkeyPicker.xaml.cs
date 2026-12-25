using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace TransparentTwitchChatWPF.View.Settings;

/// <summary>
/// Shows a hotkey with buttons to change and clear it. Change waits for one key combination; Esc keeps the old one.
/// </summary>
public partial class HotkeyPicker : UserControl
{
    public static readonly DependencyProperty HotkeyProperty =
        DependencyProperty.Register(nameof(Hotkey), typeof(Hotkey), typeof(HotkeyPicker),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
                (picker, _) => ((HotkeyPicker)picker).ShowKeys()));

    private static readonly Brush WaitingBorder = new SolidColorBrush(Color.FromRgb(0x91, 0x46, 0xFF));
    private readonly Brush _normalBorder;
    private bool _isWaiting;

    public Hotkey Hotkey { get => (Hotkey)GetValue(HotkeyProperty); set => SetValue(HotkeyProperty, value); }

    public HotkeyPicker()
    {
        InitializeComponent();
        _normalBorder = KeysBox.BorderBrush;
        ShowKeys();

        // The row names this control after the hotkey; "Change" alone doesn't say what it changes.
        Loaded += (_, _) =>
        {
            string name = AutomationProperties.GetName(this);
            AutomationProperties.SetName(ChangeButton, $"Change {name}");
            AutomationProperties.SetName(ClearButton, $"Clear {name}");
        };
    }

    private void ShowKeys()
    {
        bool isSet = Hotkey != null && Hotkey.Key != Key.None;
        KeysText.Text = _isWaiting ? "Press the new keys..." : isSet ? Hotkey.ToString() : "Not set";
        KeysText.Opacity = isSet && !_isWaiting ? 1 : 0.7;
        KeysBox.BorderBrush = _isWaiting ? WaitingBorder : _normalBorder;
        ClearButton.IsEnabled = isSet;
    }

    private void Change_Click(object sender, RoutedEventArgs e)
    {
        _isWaiting = true;
        ShowKeys();
        Keyboard.Focus(KeysBox);
    }

    private void Clear_Click(object sender, RoutedEventArgs e)
    {
        Hotkey = null;
    }

    private void KeysBox_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        StopWaiting();
    }

    private void KeysBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (!_isWaiting) return;

        // Also keeps Enter and Esc from closing the window.
        e.Handled = true;

        // When Alt is pressed, SystemKey has the actual key.
        Key key = e.Key == Key.System ? e.SystemKey : e.Key;
        ModifierKeys modifiers = Keyboard.Modifiers;

        if (key == Key.Escape && modifiers == ModifierKeys.None)
        {
            StopWaiting();
            return;
        }

        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift
            or Key.LWin or Key.RWin or Key.Clear or Key.OemClear or Key.Apps)
        {
            return; // Wait for the rest of the combination.
        }

        Hotkey = new Hotkey(key, modifiers);
        StopWaiting();
    }

    private void StopWaiting()
    {
        if (!_isWaiting) return;
        _isWaiting = false;
        ShowKeys();
    }
}
