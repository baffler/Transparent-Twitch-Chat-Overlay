using NuGet.Versioning;
using Velopack.Locators;

namespace TransparentTwitchChatWPF;

public static class AppInfo
{
    public static string Version { 
        get 
        {
            IVelopackLocator locator = VelopackLocator.Current;
            SemanticVersion currentVersion = locator.CurrentlyInstalledVersion;

            if (currentVersion != null)
            {
                return currentVersion.ToString();
            }
            else
            {
                return $"1.1.x";
            }
        } 
    }

    public static string ContentDir
    {
        get
        {
            IVelopackLocator locator = VelopackLocator.Current;
            if (locator == null)
            {
                return string.Empty;
            }
            return locator.AppContentDir;
        }
    }

    /// <summary>The folder with Update.exe in it. "current" is inside this one.</summary>
    public static string RootDir => VelopackLocator.Current.RootAppDir;

    public static string UpdaterTempDir => VelopackLocator.Current.AppTempDir;

    /// <summary>
    /// False when the app runs from Visual Studio or a build folder. Only an installed or portable copy can update.
    /// </summary>
    public static bool IsInstalled => VelopackLocator.Current?.CurrentlyInstalledVersion != null;

    public static bool IsPortable {
        get {
            IVelopackLocator locator = VelopackLocator.Current;
            if (locator == null)
            {
                return false;
            }
            return locator.IsPortable;
        }
    }
}
