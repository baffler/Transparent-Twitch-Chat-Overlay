using System.Collections.Specialized;
using System.Windows;
using TransparentTwitchChatWPF.Utils;

namespace TransparentTwitchChatWPF;

// The widget part of the main window. Widget addresses often contain private keys, so never log them.
public partial class MainWindow : IWidgetManager
{
    private static readonly string[] _widgetUrlSchemes = { "http", "https", "file", "data" };

    public event Action WidgetsChanged;

    private static StringCollection WidgetUrls => App.Settings.GeneralSettings.CustomWindows ??= new StringCollection();

    public IReadOnlyList<WidgetInfo> GetWidgets()
    {
        return WidgetUrls.Cast<string>().Select(GetWidgetInfo).ToList();
    }

    public void AddWidget(Window owner)
    {
        if (!hasWebView2Runtime) return;

        var dialog = new Input_Custom { Owner = owner, ValidateUrl = url => GetWidgetUrlError(url) };

        if (dialog.ShowDialog() == true)
            CreateNewWindow(dialog.Url, dialog.DisplayName, dialog.CustomCSS, dialog.AllowInteraction);
    }

    public void EditWidget(string id, Window owner)
    {
        string oldUrl = FindWidgetUrl(id);
        if (oldUrl == null) return;

        var widget = OpenSavedWidget(oldUrl);

        var dialog = new Input_Custom
        {
            Title = "Edit Widget",
            Owner = owner,
            ValidateUrl = url => url == oldUrl ? null : GetWidgetUrlError(url),
            Url = oldUrl,
            DisplayName = widget.DisplayName == widget.HashCode ? "" : widget.DisplayName,
            CustomCSS = widget.customCSS,
            AllowInteraction = widget.AllowInteraction
        };

        if (dialog.ShowDialog() != true) return;

        widget = OpenSavedWidget(oldUrl); // It can have crashed while the dialog was open
        widget.Edit(dialog.Url, dialog.DisplayName, dialog.CustomCSS, dialog.AllowInteraction);

        if (dialog.Url != oldUrl)
        {
            // The widget is already saved under its new address, so nothing is lost if the app stops in between
            WidgetUrls[WidgetUrls.IndexOf(oldUrl)] = dialog.Url;
            SaveWidgetList();
            App.Settings.Tracker.Forget(id);
        }

        OnWidgetsChanged();
    }

    public void RemoveWidget(string id)
    {
        string url = FindWidgetUrl(id);
        if (url == null) return;

        // Closing a widget's window asks the user and then removes the widget, so there's nothing to ask here
        var widget = FindWidgetWindow(url);
        if (widget != null)
            widget.Close();
        else if (CustomWindow.ConfirmRemove(GetWidgetInfo(url)))
            RemoveCustomWindow(url);
    }

    public void OnWidgetsChanged()
    {
        WidgetsChanged?.Invoke();
    }

    private void CreateNewWindowDialog(Window owner = null)
    {
        AddWidget(owner);
    }

    public void CreateNewWindow(string URL, string displayName, string CustomCSS, bool allowInteraction)
    {
        var widget = OpenNewCustomWindow(URL, displayName, CustomCSS, allowInteraction);

        // Older versions left the saved file of a removed widget behind. If this address has one,
        // the window has just loaded it, but what the user entered now comes first.
        widget.Edit(URL, displayName, CustomCSS, allowInteraction);

        WidgetUrls.Add(URL);
        SaveWidgetList();
        OnWidgetsChanged();
    }

    /// <summary>
    /// Deletes a widget's settings. Its window calls this after the user confirmed and it has closed.
    /// </summary>
    public void RemoveCustomWindow(string url)
    {
        WidgetUrls.Remove(url);
        SaveWidgetList();
        App.Settings.Tracker.Forget(Hasher.Create64BitHash(url));
        OnWidgetsChanged();
    }

    private void OpenSavedWidgets()
    {
        foreach (string url in WidgetUrls.Cast<string>().ToList())
            OpenSavedWidget(url);
    }

    /// <summary>
    /// Returns the widget's window. Opens it if it isn't there yet, or not anymore because its browser crashed.
    /// </summary>
    private CustomWindow OpenSavedWidget(string url)
    {
        // Using default values here, the window loads the saved ones once it's opened
        return FindWidgetWindow(url) ?? OpenNewCustomWindow(url, "", "", false);
    }

    private CustomWindow OpenNewCustomWindow(string URL, string displayName, string CustomCSS, bool allowInteraction)
    {
        CustomWindow newWindow = new CustomWindow(this, URL, displayName, CustomCSS, allowInteraction);
        newWindow.Closed += (s, e) => windows.Remove(newWindow);
        windows.Add(newWindow);
        newWindow.Show();
        return newWindow;
    }

    private CustomWindow FindWidgetWindow(string url)
    {
        return windows.OfType<CustomWindow>().FirstOrDefault(w => w.Url == url);
    }

    private static string FindWidgetUrl(string id)
    {
        return WidgetUrls.Cast<string>().FirstOrDefault(url => Hasher.Create64BitHash(url) == id);
    }

    private WidgetInfo GetWidgetInfo(string url)
    {
        string name = FindWidgetWindow(url)?.DisplayName;

        if (name == null)
        {
            var saved = App.Settings.Tracker.Store.GetData(Hasher.Create64BitHash(url));
            name = saved.TryGetValue(nameof(CustomWindow.DisplayName), out object value) ? value as string : null;
        }

        return new WidgetInfo(url, name);
    }

    /// <summary>
    /// Returns what's wrong with the address of a new widget, or null if it can be used.
    /// </summary>
    private static string GetWidgetUrlError(string url)
    {
        if (string.IsNullOrEmpty(url))
            return "Enter the address of the page to show.";

        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri uri) || !_widgetUrlSchemes.Contains(uri.Scheme))
            return "That address isn't valid. Enter the full address, starting with https://";

        if (WidgetUrls.Contains(url))
            return "You already have a widget with that address.";

        return null;
    }

    /// <summary>
    /// Saves only the list of widgets. The settings window may have other changes that aren't saved yet,
    /// and saving everything would keep those even if the user cancels.
    /// </summary>
    private static void SaveWidgetList()
    {
        var store = App.Settings.Tracker.Store;
        var saved = store.GetData(nameof(AppSettings));

        if (saved.TryGetValue(nameof(AppSettings.GeneralSettings), out object value) && value is GeneralSettings general)
        {
            general.CustomWindows = WidgetUrls;
            store.SetData(nameof(AppSettings), saved);
        }
        else
        {
            App.Settings.Persist();
        }
    }
}
