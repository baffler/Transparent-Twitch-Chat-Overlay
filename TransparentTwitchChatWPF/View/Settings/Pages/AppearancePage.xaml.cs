using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using TransparentTwitchChatWPF.Helpers;
using TransparentTwitchChatWPF.Utils;

namespace TransparentTwitchChatWPF.View.Settings;

/// <summary>
/// How chat looks. NativeChat has its own web page with a live preview; the other chat types have a theme and CSS here.
/// The web page gets its settings from window.appSettings and hands them back from getSettingsData().
/// </summary>
public partial class AppearancePage : UserControl
{
    private const string MissingFiles =
        "The Appearance page is missing. You can bring NativeChat's files back with \"Restore chat files\" on the App page.";

    private readonly SettingsDraft _draft;
    private WebView2 _webView;
    private bool _isReady;

    public AppearancePage(SettingsDraft draft)
    {
        InitializeComponent();
        DataContext = draft;
        _draft = draft;
        _draft.PropertyChanged += Draft_PropertyChanged;
        Loaded += async (_, _) => await ShowWebPageAsync();
    }

    public void Close()
    {
        _draft.PropertyChanged -= Draft_PropertyChanged;
        RemoveWebView();
    }

    /// <summary>
    /// Copies what the user picked on the web page into the draft. False if the page didn't answer.
    /// If the page was never opened there's nothing to copy, and the saved look stays as it is.
    /// </summary>
    public async Task<bool> CollectAsync()
    {
        if (!_isReady) return true;

        try
        {
            string result = await _webView.CoreWebView2.ExecuteScriptAsync("getSettingsData()").WaitAsync(TimeSpan.FromSeconds(5));
            string json = JsonSerializer.Deserialize<string>(result);
            return !string.IsNullOrEmpty(json) && _draft.ApplyAppearanceJson(json);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Could not read the Appearance page: {ex.Message}");
            return false;
        }
    }

    private async void Draft_PropertyChanged(object sender, PropertyChangedEventArgs e)
    {
        // An empty name is sent when the chat type changes.
        if (string.IsNullOrEmpty(e.PropertyName) && IsLoaded)
            await ShowWebPageAsync();
    }

    private async Task ShowWebPageAsync()
    {
        if (!_draft.IsNativeChat || _webView != null) return;

        if (!File.Exists(Path.Combine(OverlayPathHelper.GetNativeChatPath(), "index.html")))
        {
            ShowProblem(MissingFiles);
            return;
        }

        ProblemPanel.Visibility = Visibility.Collapsed;
        var webView = _webView = new WebView2 { DefaultBackgroundColor = System.Drawing.Color.FromArgb(0x22, 0x22, 0x22) };

        try
        {
            WebHost.Children.Add(webView);
            await webView.EnsureCoreWebView2Async(await WebView2EnvironmentManager.GetEnvironmentAsync());
            if (_webView != webView) return; // The window was closed in the meantime.

            CoreWebView2 core = webView.CoreWebView2;
            core.NavigationStarting += WebView_NavigationStarting;
            core.NewWindowRequested += WebView_NewWindowRequested;
            core.NavigationCompleted += WebView_NavigationCompleted;
            core.ProcessFailed += WebView_ProcessFailed;
            core.SetVirtualHostNameToFolderMapping(OverlayPathHelper.GetNativeChatHostname(),
                OverlayPathHelper.GetNativeChatPath(), CoreWebView2HostResourceAccessKind.DenyCors);

            await core.AddScriptToExecuteOnDocumentCreatedAsync($"window.appSettings = {_draft.GetNativeChatJson()};");
            if (_webView != webView) return;

            // The number keeps an updated page from being served from the cache.
            core.Navigate($"{OverlayPathHelper.GetNativeChatOrigin()}/index.html?v={DateTimeOffset.UtcNow.ToUnixTimeSeconds()}");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Could not open the Appearance page: {ex.Message}");
            if (_webView == webView) ShowProblem("The Appearance page couldn't be opened.");
        }
    }

    private void WebView_NavigationStarting(object sender, CoreWebView2NavigationStartingEventArgs e)
    {
        // Only the settings page itself opens here. Links go to the browser.
        if (OverlayPathHelper.IsNativeChatUri(e.Uri)) return;

        e.Cancel = true;
        ShellHelper.OpenWebLinkFromPage(e.Uri);
    }

    private void WebView_NewWindowRequested(object sender, CoreWebView2NewWindowRequestedEventArgs e)
    {
        e.Handled = true;
        ShellHelper.OpenWebLinkFromPage(e.Uri);
    }

    private void WebView_NavigationCompleted(object sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        if (e.IsSuccess)
        {
            _isReady = true;
        }
        else if (e.WebErrorStatus is not (CoreWebView2WebErrorStatus.OperationCanceled or CoreWebView2WebErrorStatus.ConnectionAborted))
        {
            // Those two are a link that went to the browser instead.
            ShowProblem(MissingFiles);
        }
    }

    private void WebView_ProcessFailed(object sender, CoreWebView2ProcessFailedEventArgs e)
    {
        // Other kinds recover by themselves.
        if (e.ProcessFailedKind is CoreWebView2ProcessFailedKind.BrowserProcessExited
            or CoreWebView2ProcessFailedKind.RenderProcessExited
            or CoreWebView2ProcessFailedKind.RenderProcessUnresponsive)
        {
            Dispatcher.InvokeAsync(() => ShowProblem("The Appearance page stopped working. Changes you made on it since opening Settings are lost."));
        }
    }

    private void ShowProblem(string text)
    {
        RemoveWebView();
        ProblemText.Text = text;
        ProblemPanel.Visibility = Visibility.Visible;
    }

    private void RemoveWebView()
    {
        _isReady = false;
        if (_webView == null) return;

        WebView2 webView = _webView;
        _webView = null;
        WebHost.Children.Remove(webView);
        webView.Dispose();
    }

    private async void TryAgain_Click(object sender, RoutedEventArgs e)
    {
        await ShowWebPageAsync();
    }
}
