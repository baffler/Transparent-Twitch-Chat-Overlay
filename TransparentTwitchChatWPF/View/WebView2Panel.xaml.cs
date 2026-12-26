using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using TransparentTwitchChatWPF.Utils;

namespace TransparentTwitchChatWPF.View;

/// <summary>
/// Takes the place of the chat while WebView2 can't be used. Says why, and helps to fix it.
/// </summary>
public partial class WebView2Panel : UserControl
{
    private const string MicrosoftDownloadUrl = "https://developer.microsoft.com/microsoft-edge/webview2/#download-section";
    private const string AppDownloadUrl = "https://github.com/baffler/Transparent-Twitch-Chat-Overlay/releases/latest";

    private readonly DispatcherTimer _checkTimer = new() { Interval = TimeSpan.FromSeconds(2.5) };

    private Exception _error;
    private WebView2Problem _problem;
    private WebView2InstallAttempt _lastAttempt;
    private bool _wasRegistered;

    /// <summary>WebView2 can be used now.</summary>
    public event Action Ready;

    public WebView2Panel()
    {
        InitializeComponent();

        CommandBox.Text = WebView2Setup.RemoveRegistrationCommand;
        _checkTimer.Tick += (_, _) => Check();
    }

    /// <summary>
    /// Shows what's wrong, or raises <see cref="Ready"/> if nothing is.
    /// </summary>
    public void Check()
    {
        _checkTimer.Stop();

        _error = WebView2Setup.FindError();
        if (_error == null)
        {
            Visibility = Visibility.Collapsed;
            Ready?.Invoke();
            return;
        }

        // Once the old registration is gone, a repair that failed doesn't matter any more.
        bool isRegistered = WebView2Setup.IsRegisteredForEveryone();
        if (_wasRegistered && !isRegistered)
            _lastAttempt = null;
        _wasRegistered = isRegistered;

        WebView2Problem problem = WebView2Setup.GetProblem(_error, isRegistered, _lastAttempt);
        if (problem != _problem)
        {
            _problem = problem;
            ShowResult(null);
        }

        ShowProblem();
        Visibility = Visibility.Visible;

        // Notices when the user fixes it outside of the app. Trying to open a blocked file over and over
        // could make the antivirus complain every time, so that one waits for the button.
        if (problem is not (WebView2Problem.LoaderBlocked or WebView2Problem.Unknown))
            _checkTimer.Start();
    }

    public string GetDetails() => WebView2Setup.GetDetails(_problem, _error, _lastAttempt);

    private void ShowProblem()
    {
        string steps = null;

        switch (_problem)
        {
            case WebView2Problem.NotInstalled:
                TitleText.Text = "WebView2 isn't installed";
                MessageText.Text = "The app needs this free component from Microsoft to show the chat.";
                ActionButton.Content = "Download and install";
                break;

            case WebView2Problem.InstallFailed:
                TitleText.Text = "WebView2 didn't install";
                MessageText.Text = _lastAttempt.Error == null
                    ? "The installer finished, but WebView2 still isn't there."
                    : $"The installer stopped: {_lastAttempt.Error}";
                ActionButton.Content = "Try again";
                break;

            case WebView2Problem.NeedsRepair:
                TitleText.Text = "WebView2 needs a repair";
                MessageText.Text = "Windows says it's installed, but parts of it are missing. This can happen after a program removes Microsoft Edge.\n\n"
                    + "Windows will ask for permission to repair it.";
                ActionButton.Content = "Repair WebView2";
                break;

            case WebView2Problem.RepairFailed:
                TitleText.Text = "The repair didn't work";
                MessageText.Text = _lastAttempt.Error == null
                    ? "The installer finished, but WebView2 still can't be used."
                    : $"The installer stopped: {_lastAttempt.Error}";
                steps = "An old entry in Windows is in the way. To remove it:\n"
                    + "1. Right-click the Start button and pick Terminal (Admin) or PowerShell (Admin).\n"
                    + "2. Paste this command there and press Enter.\n"
                    + "3. Come back here to install WebView2.";
                ActionButton.Content = "Try the repair again";
                break;

            case WebView2Problem.LoaderBlocked:
                TitleText.Text = "A file is blocked or damaged";
                MessageText.Text = $"The app can't open {WebView2Setup.LoaderFileName}, a Microsoft file that comes with it. Your antivirus may have blocked it.";
                steps = $"1. Look for {WebView2Setup.LoaderFileName} in your antivirus's history or quarantine.\n"
                    + "2. Restore the file and allow it. You don't need to turn the antivirus off.\n"
                    + "3. Try again. If the file isn't there, download the app again and install it.";
                ActionButton.Content = "Try again";
                break;

            default:
                TitleText.Text = "WebView2 can't start";
                MessageText.Text = _error.Message;
                ActionButton.Content = "Try again";
                break;
        }

        StepsText.Text = steps ?? string.Empty;
        ShowIf(StepsText, steps != null);
        ShowIf(CommandPanel, _problem == WebView2Problem.RepairFailed);
        ShowIf(MicrosoftLink, _problem is WebView2Problem.NotInstalled or WebView2Problem.InstallFailed);
        ShowIf(AppLinks, _problem == WebView2Problem.LoaderBlocked);
    }

    private async void Action_Click(object sender, RoutedEventArgs e)
    {
        bool usesInstaller = _problem is not (WebView2Problem.LoaderBlocked or WebView2Problem.Unknown);
        ShowResult(null);

        if (usesInstaller)
            await RunInstallerAsync(asAdmin: _problem is WebView2Problem.NeedsRepair or WebView2Problem.RepairFailed);

        Check();

        // Without this, the button looks broken when nothing changed.
        if (!usesInstaller && _error != null)
            ShowResult($"Still not working ({DateTime.Now:T})");
    }

    private async Task RunInstallerAsync(bool asAdmin)
    {
        const int errorCancelled = 1223;

        _checkTimer.Stop();
        ActionButton.IsEnabled = false;
        ActionButton.Content = asAdmin ? "Repairing..." : "Installing...";

        // The app can be running as administrator, and then the installer does too.
        bool isAdmin = asAdmin || Environment.IsPrivilegedProcess;

        try
        {
            var start = new ProcessStartInfo(WebView2Setup.InstallerPath) { UseShellExecute = true };
            if (asAdmin)
                start.Verb = "runas";

            using Process installer = Process.Start(start);
            await installer.WaitForExitAsync();

            _lastAttempt = new WebView2InstallAttempt(installer.ExitCode == 0 ? null : $"error 0x{installer.ExitCode:X8}", isAdmin);
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == errorCancelled)
        {
            ShowResult("Windows didn't get permission, so nothing was changed.");
        }
        catch (Exception ex)
        {
            _lastAttempt = new WebView2InstallAttempt(ex.Message, isAdmin);
        }
        finally
        {
            ActionButton.IsEnabled = true;
        }
    }

    private void ShowResult(string text)
    {
        ResultText.Text = text ?? string.Empty;
        ShowIf(ResultText, text != null);
    }

    private static void ShowIf(UIElement element, bool isVisible)
    {
        element.Visibility = isVisible ? Visibility.Visible : Visibility.Collapsed;
    }

    private void CopyCommand_Click(object sender, RoutedEventArgs e)
    {
        if (TryCopy(CommandBox.Text))
        {
            CopyCommandButton.Content = "Copied";
            return;
        }

        CommandBox.Focus();
        CommandBox.SelectAll();
        CopyCommandButton.Content = "Press Ctrl+C";
    }

    private void CopyDetails_Click(object sender, RoutedEventArgs e)
    {
        CopyDetailsText.Text = TryCopy(GetDetails()) ? "Copied" : "Couldn't copy. Click to try again";
    }

    private static bool TryCopy(string text)
    {
        try
        {
            Clipboard.SetText(text);
            return true;
        }
        catch (ExternalException)
        {
            // Another program is using the clipboard.
            return false;
        }
    }

    private void Microsoft_Click(object sender, RoutedEventArgs e) => ShellHelper.OpenUrl(MicrosoftDownloadUrl);

    private void AppDownload_Click(object sender, RoutedEventArgs e) => ShellHelper.OpenUrl(AppDownloadUrl);

    private void AppFolder_Click(object sender, RoutedEventArgs e) => ShellHelper.OpenFolder(AppContext.BaseDirectory);
}
