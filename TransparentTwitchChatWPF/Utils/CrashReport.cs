using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Web.WebView2.Core;

namespace TransparentTwitchChatWPF.Utils;

/// <summary>
/// The text about a crash: a short reason for the user, and the details for a bug report.
/// </summary>
public sealed class CrashReport
{
    private const string NewIssueUrl = "https://github.com/baffler/Transparent-Twitch-Chat-Overlay/issues/new";

    // With a longer link, GitHub loses the text when the user has to sign in first, or doesn't open at all.
    public const int MaxIssueUrlLength = 4000;

    private const int MaxTitleLength = 100;

    public string Reason { get; }
    public string Details { get; }

    /// <summary>Opens a new issue with the details filled in. Nothing is posted until the user does it.</summary>
    public string IssueUrl { get; }

    public CrashReport(Exception exception)
    {
        Reason = HideUserFolder(GetReason(exception));
        Details = HideUserFolder($"{Reason}\n\n{GetVersions()}\n\n{exception}").ReplaceLineEndings();
        IssueUrl = GetIssueUrl(Reason, Details);
    }

    private static string GetReason(Exception exception)
    {
        Exception cause = exception.GetBaseException();

        // The message of a Windows error that came through COM can be about something else entirely.
        // "The requested resource is in use" showed up as "Expecting object to be local", for example.
        bool isWindowsError = cause is COMException && (cause.HResult >>> 16) == 0x8007;
        string reason = isWindowsError ? new Win32Exception(cause.HResult & 0xFFFF).Message : cause.Message;

        return string.IsNullOrWhiteSpace(reason) ? cause.GetType().Name : reason.Trim();
    }

    internal static string GetVersions()
    {
        string app = TryGet(() => !AppInfo.IsInstalled ? "development build"
            : AppInfo.IsPortable ? $"{AppInfo.Version} (portable)"
            : AppInfo.Version);
        string webView = TryGet(() => CoreWebView2Environment.GetAvailableBrowserVersionString());

        return $"App: {app}\nWindows: {Environment.OSVersion.Version}\n.NET: {Environment.Version}\nWebView2: {webView}";
    }

    // Anything can be broken after a crash, and the rest of the report is still useful.
    private static string TryGet(Func<string> getValue)
    {
        try
        {
            return getValue();
        }
        catch (Exception ex)
        {
            return $"unknown ({ex.GetType().Name})";
        }
    }

    /// <summary>
    /// File paths often have the user's name in them, and issues are public.
    /// </summary>
    internal static string HideUserFolder(string text)
    {
        string folder = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return folder.Length == 0 ? text : text.Replace(folder, "%USERPROFILE%", StringComparison.OrdinalIgnoreCase);
    }

    private static string GetIssueUrl(string reason, string details)
    {
        string title = "Crash: " + reason.ReplaceLineEndings(" ");
        if (title.Length > MaxTitleLength)
            title = title[..MaxTitleLength] + "...";

        details = details.ReplaceLineEndings("\n");
        string url = BuildUrl(title, details, "");

        // Escaping only makes text longer, so anything past the limit can go right away.
        if (url.Length > MaxIssueUrlLength && details.Length > MaxIssueUrlLength)
            details = details[..MaxIssueUrlLength];

        while (url.Length > MaxIssueUrlLength && details.Length > 0)
        {
            details = details[..Math.Max(0, details.Length - 50)];
            url = BuildUrl(title, details, "\n\n(The rest didn't fit. Use \"Copy details\" in the crash window to get all of it.)");
        }

        return url;
    }

    private static string BuildUrl(string title, string details, string note)
    {
        string body = $"**What were you doing when it crashed?**\n\n\n\n**Details**\n```text\n{details}\n```{note}";
        return $"{NewIssueUrl}?title={Uri.EscapeDataString(title)}&body={Uri.EscapeDataString(body)}";
    }
}
