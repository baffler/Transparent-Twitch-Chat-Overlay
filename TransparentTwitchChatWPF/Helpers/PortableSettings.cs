using System.IO;

namespace TransparentTwitchChatWPF.Helpers;

/// <summary>
/// Finds the settings folder of a portable copy: "settings", next to the "current" folder.
/// Versions 1.1.5 to 1.1.7 kept it inside "current", which an update replaces as a whole,
/// so settings found there are copied to the new place.
/// </summary>
public static class PortableSettings
{
    private const string FolderName = "settings";
    private const string MainFile = "AppSettings.json";

    /// <param name="rootFolder">The folder the user extracted, with Update.exe in it.</param>
    /// <param name="appFolder">The "current" folder inside it.</param>
    public static string FindFolder(string rootFolder, string appFolder)
    {
        string folder = Path.Combine(rootFolder, FolderName);
        string oldFolder = Path.Combine(appFolder, FolderName);

        // Someone extracted this version over an older one.
        if (HasSettings(oldFolder) && !HasSettings(folder))
        {
            try
            {
                CopySettings(oldFolder, folder);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Starting empty would look like the settings are gone. The next start tries again.
                return oldFolder;
            }
        }

        return folder;
    }

    /// <summary>
    /// Runs right after an update. The updater has moved the old "current" folder into its temp folder,
    /// and deletes it as soon as this is done.
    /// </summary>
    public static void RescueFromReplacedVersion(string rootFolder, string updaterTempFolder)
    {
        string folder = Path.Combine(rootFolder, FolderName);
        if (HasSettings(folder) || !Directory.Exists(updaterTempFolder)) return;

        // An update that failed earlier can leave its own folder behind, so take the newest settings.
        string replaced = Directory.GetDirectories(updaterTempFolder)
            .Select(version => Path.Combine(version, FolderName))
            .Where(HasSettings)
            .MaxBy(settings => File.GetLastWriteTimeUtc(Path.Combine(settings, MainFile)));

        if (replaced != null)
            CopySettings(replaced, folder);
    }

    private static bool HasSettings(string folder) => File.Exists(Path.Combine(folder, MainFile));

    private static void CopySettings(string from, string to)
    {
        // The main file goes last and appears in one step: once it's there, the copy counts as done.
        foreach (string file in Directory.GetFiles(from, "*", SearchOption.AllDirectories)
                     .OrderBy(file => file == Path.Combine(from, MainFile)))
        {
            string target = Path.Combine(to, Path.GetRelativePath(from, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target));

            Retry(() =>
            {
                File.Copy(file, target + ".tmp", overwrite: true);
                File.Move(target + ".tmp", target, overwrite: true);
            });
        }
    }

    // A virus scanner can hold on to a file for a moment.
    private static void Retry(Action action)
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                action();
                return;
            }
            catch (Exception ex) when (attempt < 5 && ex is IOException or UnauthorizedAccessException)
            {
                Thread.Sleep(200);
            }
        }
    }
}
