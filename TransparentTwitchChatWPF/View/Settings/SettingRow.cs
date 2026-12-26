using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace TransparentTwitchChatWPF.View.Settings;

/// <summary>
/// One setting: its label and explanation on the left and its control on the right,
/// or underneath with IsWide. The look is in SettingsStyles.xaml.
/// </summary>
public class SettingRow : ContentControl
{
    public static readonly DependencyProperty LabelProperty =
        DependencyProperty.Register(nameof(Label), typeof(string), typeof(SettingRow), new PropertyMetadata(string.Empty, (row, _) => ((SettingRow)row).NameControl()));

    public static readonly DependencyProperty NoteProperty =
        DependencyProperty.Register(nameof(Note), typeof(string), typeof(SettingRow), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty ErrorProperty =
        DependencyProperty.Register(nameof(Error), typeof(string), typeof(SettingRow), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty IsWideProperty =
        DependencyProperty.Register(nameof(IsWide), typeof(bool), typeof(SettingRow), new PropertyMetadata(false));

    public string Label { get => (string)GetValue(LabelProperty); set => SetValue(LabelProperty, value); }
    public string Note { get => (string)GetValue(NoteProperty); set => SetValue(NoteProperty, value); }
    public string Error { get => (string)GetValue(ErrorProperty); set => SetValue(ErrorProperty, value); }
    public bool IsWide { get => (bool)GetValue(IsWideProperty); set => SetValue(IsWideProperty, value); }

    protected override void OnContentChanged(object oldContent, object newContent)
    {
        base.OnContentChanged(oldContent, newContent);
        NameControl();
    }

    // Screen readers read this when the control gets focus.
    private void NameControl()
    {
        if (Content is DependencyObject control && !string.IsNullOrEmpty(Label) &&
            string.IsNullOrEmpty(AutomationProperties.GetName(control)) &&
            Content is not Button)
        {
            AutomationProperties.SetName(control, Label);
        }
    }
}
