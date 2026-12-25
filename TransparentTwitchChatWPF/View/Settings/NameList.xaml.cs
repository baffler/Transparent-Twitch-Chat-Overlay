using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace TransparentTwitchChatWPF.View.Settings;

/// <summary>
/// A list of Twitch usernames with a box to add more. Several names can be pasted at once.
/// </summary>
public partial class NameList : UserControl
{
    public static readonly DependencyProperty NamesProperty =
        DependencyProperty.Register(nameof(Names), typeof(ObservableCollection<string>), typeof(NameList));

    public ObservableCollection<string> Names
    {
        get => (ObservableCollection<string>)GetValue(NamesProperty);
        set => SetValue(NamesProperty, value);
    }

    public NameList()
    {
        InitializeComponent();
    }

    /// <summary>Adds what's in the box. Save calls this too, for people who type a name and don't press Add.</summary>
    public void AddTypedNames()
    {
        foreach (string text in NewName.Text.Split(new[] { ',', ';', ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
        {
            string name = SettingsDraft.CleanChannel(text);
            if (name.Length > 0 && !Names.Contains(name, StringComparer.OrdinalIgnoreCase))
                Names.Add(name);
        }
        NewName.Clear();
    }

    private void Add_Click(object sender, RoutedEventArgs e)
    {
        AddTypedNames();
        NewName.Focus();
    }

    private void NewName_KeyDown(object sender, KeyEventArgs e)
    {
        // An empty box lets Enter through to the Save button.
        if (e.Key != Key.Enter || string.IsNullOrWhiteSpace(NewName.Text)) return;
        AddTypedNames();
        e.Handled = true;
    }

    private void Remove_Click(object sender, RoutedEventArgs e)
    {
        Names.Remove((string)((FrameworkElement)sender).DataContext);
    }
}
