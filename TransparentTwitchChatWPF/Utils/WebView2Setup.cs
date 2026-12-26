using System.IO;
using System.Text;
using Microsoft.Web.WebView2.Core;
using Microsoft.Win32;

namespace TransparentTwitchChatWPF.Utils;

public enum WebView2Problem
{
    None,
    NotInstalled,
    InstallFailed,

    /// <summary>
    /// Windows has it registered for everyone, but it can't be found. Programs that remove Edge can leave this behind.
    /// Microsoft's installer then refuses to run without administrator rights ("already installed for the system").
    /// </summary>
    NeedsRepair,

    /// <summary>The installer couldn't repair it as administrator either.</summary>
    RepairFailed,

    /// <summary>WebView2Loader.dll comes with this app, so installing WebView2 doesn't help.</summary>
    LoaderBlocked,

    Unknown,
}

/// <param name="Error">What went wrong, or null if the installer reported success.</param>
public sealed record WebView2InstallAttempt(string Error, bool AsAdmin);

/// <summary>
/// Finds out why WebView2 can't be used.
/// </summary>
public static class WebView2Setup
{
    public const string LoaderFileName = "WebView2Loader.dll";

    private const string RuntimeId = "{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}";

    /// <summary>
    /// Removes the registration that stops Microsoft's installer. It has to run as administrator.
    /// </summary>
    public const string RemoveRegistrationCommand =
        $@"reg delete ""HKLM\SOFTWARE\WOW6432Node\Microsoft\EdgeUpdate\Clients\{RuntimeId}"" /f";

    public static string InstallerPath => Path.Combine(AppContext.BaseDirectory, "MicrosoftEdgeWebview2Setup.exe");

    /// <summary>
    /// Returns null if WebView2 can be used.
    /// </summary>
    public static Exception FindError()
    {
        try
        {
            string version = CoreWebView2Environment.GetAvailableBrowserVersionString();
            return string.IsNullOrEmpty(version) ? new WebView2RuntimeNotFoundException() : null;
        }
        catch (Exception ex)
        {
            return ex;
        }
    }

    public static WebView2Problem GetProblem(Exception error, bool isRegistered, WebView2InstallAttempt lastAttempt)
    {
        return error switch
        {
            null => WebView2Problem.None,
            DllNotFoundException or BadImageFormatException => WebView2Problem.LoaderBlocked,
            WebView2RuntimeNotFoundException when isRegistered =>
                lastAttempt?.AsAdmin == true ? WebView2Problem.RepairFailed : WebView2Problem.NeedsRepair,
            WebView2RuntimeNotFoundException =>
                lastAttempt == null ? WebView2Problem.NotInstalled : WebView2Problem.InstallFailed,
            _ => WebView2Problem.Unknown,
        };
    }

    /// <summary>
    /// True if WebView2 is registered for all users. It can be registered without being there.
    /// </summary>
    public static bool IsRegisteredForEveryone()
    {
        string version = ReadValue(RegistryHive.LocalMachine, "Clients", "pv");
        return !string.IsNullOrEmpty(version) && version != "0.0.0.0";
    }

    /// <summary>
    /// Everything that's needed to find the cause from a bug report.
    /// </summary>
    public static string GetDetails(WebView2Problem problem, Exception error, WebView2InstallAttempt lastAttempt)
    {
        var text = new StringBuilder();
        text.AppendLine($"WebView2 problem: {problem}");
        text.AppendLine(CrashReport.GetVersions());

        if (lastAttempt != null)
            text.AppendLine($"Installer{(lastAttempt.AsAdmin ? " (as administrator)" : "")}: {lastAttempt.Error ?? "no error"}");

        foreach (RegistryHive hive in new[] { RegistryHive.LocalMachine, RegistryHive.CurrentUser })
        {
            string folder = ReadValue(hive, "ClientState", "EBWebView");
            string state = folder == null ? "none"
                : File.Exists(Path.Combine(folder, "EBWebView", "x64", "EmbeddedBrowserWebView.dll")) ? folder
                : $"{folder} (files missing)";
            text.AppendLine($"{hive}: registered {ReadValue(hive, "Clients", "pv") ?? "no"}, folder {state}");
        }

        // These make WebView2 look somewhere else, so it can be installed and still not be found.
        bool isRedirected = Environment.GetEnvironmentVariable("WEBVIEW2_BROWSER_EXECUTABLE_FOLDER") != null
            || HasFolderPolicy(RegistryHive.LocalMachine) || HasFolderPolicy(RegistryHive.CurrentUser);
        text.AppendLine($"Redirected to another folder: {(isRedirected ? "yes" : "no")}");

        foreach (string path in GetLoaderPaths())
        {
            var file = new FileInfo(path);
            text.AppendLine($"{path}: {(file.Exists ? $"{file.Length} bytes" : "missing")}");
        }

        text.AppendLine().Append(error);
        return CrashReport.HideUserFolder(text.ToString()).ReplaceLineEndings();
    }

    /// <summary>
    /// .NET unpacks one copy to the temp folder and looks there first. The copy next to the app is used if that one is blocked.
    /// </summary>
    private static IEnumerable<string> GetLoaderPaths()
    {
        string folders = AppContext.GetData("NATIVE_DLL_SEARCH_DIRECTORIES") as string ?? "";
        return folders.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Append(AppContext.BaseDirectory)
            .Select(folder => Path.GetFullPath(Path.Combine(folder, LoaderFileName)))
            .Distinct(StringComparer.OrdinalIgnoreCase);
    }

    private static bool HasFolderPolicy(RegistryHive hive)
    {
        try
        {
            using RegistryKey root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
            using RegistryKey key = root.OpenSubKey(@"SOFTWARE\Policies\Microsoft\Edge\WebView2\BrowserExecutableFolder");
            return key?.ValueCount > 0;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static string ReadValue(RegistryHive hive, string group, string name)
    {
        try
        {
            using RegistryKey root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry32);
            using RegistryKey key = root.OpenSubKey($@"SOFTWARE\Microsoft\EdgeUpdate\{group}\{RuntimeId}");
            return key?.GetValue(name) as string;
        }
        catch (Exception)
        {
            // Not being allowed to read it is the same as not having it here.
            return null;
        }
    }
}
