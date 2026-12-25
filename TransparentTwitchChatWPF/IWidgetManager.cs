using System.IO;
using System.Windows;
using TransparentTwitchChatWPF.Utils;

namespace TransparentTwitchChatWPF;

/// <summary>
/// The user's widgets: extra overlay windows that show any web page.
/// Each action shows its own dialogs. Changes take effect and are saved right away,
/// so they don't depend on the settings window being saved or cancelled.
/// </summary>
public interface IWidgetManager
{
    /// <summary>
    /// Raised after a widget is added, edited or removed, including from the widget's own window.
    /// </summary>
    event Action WidgetsChanged;

    IReadOnlyList<WidgetInfo> GetWidgets();
    void AddWidget(Window owner);
    void EditWidget(string id, Window owner);
    void RemoveWidget(string id);
}

/// <summary>
/// What the settings page shows for a widget. Leaves out the address, because it can contain private keys.
/// </summary>
public class WidgetInfo
{
    public string Id { get; }
    public string Name { get; }
    public string Site { get; }

    public WidgetInfo(string url, string displayName)
    {
        Id = Hasher.Create64BitHash(url);

        // A widget without a name uses its id as the window title
        Name = string.IsNullOrWhiteSpace(displayName) || displayName == Id ? "Unnamed widget" : displayName;
        Site = GetSite(url);
    }

    public override string ToString() => Name;

    private static string GetSite(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri uri))
            return "Invalid address";

        if (uri.IsFile)
            return "Local file: " + Path.GetFileName(uri.LocalPath);

        return string.IsNullOrEmpty(uri.Host) ? "Not a website" : uri.Host;
    }
}
