using System.Windows;
using System.Windows.Controls;
using TransparentTwitchChatWPF.Utils;

namespace TransparentTwitchChatWPF.View.Settings;

/// <summary>
/// Lists the user's widgets, with buttons to add, edit and remove them.
/// </summary>
public partial class WidgetSettingsPage : UserControl
{
    private readonly IWidgetManager _widgetManager;

    // The page adds widgets itself now. This is only here until nothing subscribes to it anymore.
    public event Action WidgetCreationRequested { add { } remove { } }

    public WidgetSettingsPage(IWidgetManager widgetManager)
    {
        InitializeComponent();
        _widgetManager = widgetManager;
    }

    private void Page_Loaded(object sender, RoutedEventArgs e)
    {
        // WPF can raise Loaded more than once
        _widgetManager.WidgetsChanged -= RefreshList;
        _widgetManager.WidgetsChanged += RefreshList;
        RefreshList();
    }

    private void Page_Unloaded(object sender, RoutedEventArgs e)
    {
        // The widget manager lives as long as the app and would keep this page alive
        _widgetManager.WidgetsChanged -= RefreshList;
    }

    private void RefreshList()
    {
        var widgets = _widgetManager.GetWidgets();
        WidgetList.ItemsSource = widgets;
        WidgetScroll.Visibility = widgets.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        EmptyPanel.Visibility = widgets.Count > 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private void NewWidgetButton_Click(object sender, RoutedEventArgs e)
    {
        _widgetManager.AddWidget(Window.GetWindow(this));
    }

    private void EditButton_Click(object sender, RoutedEventArgs e)
    {
        var widget = (WidgetInfo)((FrameworkElement)sender).DataContext;
        _widgetManager.EditWidget(widget.Id, Window.GetWindow(this));
    }

    private void RemoveButton_Click(object sender, RoutedEventArgs e)
    {
        var widget = (WidgetInfo)((FrameworkElement)sender).DataContext;
        _widgetManager.RemoveWidget(widget.Id);
    }

    private void Hyperlink_RequestNavigate(object sender, System.Windows.Navigation.RequestNavigateEventArgs e)
    {
        ShellHelper.OpenUrl(e.Uri.AbsoluteUri);
        e.Handled = true;
    }
}
