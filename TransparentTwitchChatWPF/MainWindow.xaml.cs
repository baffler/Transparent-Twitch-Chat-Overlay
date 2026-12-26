using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using TransparentTwitchChatWPF.Helpers;
using Velopack;
using Velopack.Sources;
using Application = System.Windows.Application;
using Brushes = System.Windows.Media.Brushes;
using MessageBox = System.Windows.MessageBox;
using Point = System.Windows.Point;

/*
 * v1.1.1
 * - Fixed widget settings not being saved
 * - Added BTTV, FFZ, and 7TV emotes to KapChat
 * - Fixed alert sounds not showing up in the settings
 * - Widget inclusion in Bring to top Hotkey
 * 
 * v1.1.0
 * - Updated to .net8.0 and updated many dependencies
 * - Get velopack working to replace Squirrel
 * - Fix twitch integration
 * 
 * v1.0.5
 * - Replaced jChat with jCyan
 * 
 * v1.0.4
 * - Remove that little x
 * - Channel point redemptions working
 * - Background opacity fixes
 * 
 * v1.0.3
 * - Fix for KapChat not working
 * 
 * v1.0.0
 * - Added Squirrel for installing and updating the app
 * > Option to disable update checks from the message
 * 
 * v0.10.0
 * > Lock down app if no runtime installed
 * >> Display a panel with link or auto-download and install
 * > Allow interaction fix (when off)
 * > Redo the startup image (for first time launch)
 * > BTTV and FFZ get unset when switching chats
 * > KapChat customCSS gets unset when switching chats
 * > Popout CSS Editors
 * > Custom Javascript
 * > Global hotkey to force app to be topmost
 * > Update Zoom level values to match with webView2
 * > Deal with popup windows
 * > Reset settings button
 * > Tips and hints in the chat window, turn off in settings
 * 
 * v0.9.5
 * - The uninstaller will now remove stored settings/data
 * - Audio for browser enabled by default
 * - Audio device selection (for sound clips)
 * - Volume control for sounds clips
 * - Can now change the folder for sound clips
 * - Added an entry in the context menu to open Dev Tools
 * - CefSharp (Chromium) updated to 117.2.20
 * 
 * v0.9.4
 * - Filtering: can block users now
 * - Automatically checks for updates on start (Can be disabled in settings)
 * 
 * v0.9.3
 * - Added a setting to allow multiple instances
 * - Fix for crash when adding a widget with a long URL
 * - Updated CEFsharp (Chromium) and Newtsonsoft.Json to latest versions
 * ~ Known Issues:
 * ~ Jump lists no longer work if you allow multiple instances (it just launches another instance)
 * ~ Can't login to the popout Twitch, this is caused by Twitch blocking login for unsupported browsers
 * 
 * v0.9.2
 * - jChat support (this allows BetterTTV, FrankerFaceZ and 7TV emotes)
 * - CefSharp (Chromium) updated to 99.2.9
 * - Twitch popout with BTTV and FFZ emotes support - PR by: github.com/r-o-b-o-t-o
 * - Twitch popout will keep your login session - PR by: github.com/r-o-b-o-t-o
 * 
 * v0.9.1
 * - TwitchLib support for points redemption
 * - Filter settings will let you highlight certain usernames/mods/vip
 * - Possible bug fix for startup crash Load() issue.
 * - System tray icon will always be enabled for now (to prevent no interaction with app)
 * 
 * v0.9.0
 * - Chat filter settings for KapChat version
 * - Filter by allowed usernames, all mods, or all VIPs
 * - You can configure the filter settings under Chat settings and click the Open Chat Filter Settings button
 *
 * 
 * TODO:
 * > Custom CSS for widgets
 * > Memory leak with settings window?
 * > Link to sample CSS for custom CSS for the different chat types
 * Add opacity and zoom levels into the General settings
 * Save and load different css files
 * Fade out the chat when there's not been a message for awhile (useful if opacity is set high)
 * Cascade the windows when creating a new one
 * Cascade the windows when resetting their positions
 * Easier/better size grip, kinda hard to see it, or click on it right now
 * Hotkey and/or menu item to hide the chat and make it visible again
 * Allowing you to chat from the app, quickly (hotkey to enable it?)
 * Custom javascript
 *
 * 
 */

namespace TransparentTwitchChatWPF;

using Chats;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using ModernWpf.Controls;
using NAudio;
using NAudio.Wave;
using NHotkey;
using NHotkey.Wpf;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Navigation;
using System.Windows.Threading;
using TransparentTwitchChatWPF.ChatProviders;
using TransparentTwitchChatWPF.Twitch;
using TransparentTwitchChatWPF.Utils;
using TransparentTwitchChatWPF.View;
using Velopack;
using static System.Windows.Forms.VisualStyles.VisualStyleElement.Window;

/// <summary>
/// Interaction logic for MainWindow.xaml
/// </summary>
public partial class MainWindow : Window, BrowserWindow
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<MainWindow> _logger;
    private readonly TwitchService _twitchService;
    private readonly WebViewConfigurator _webViewConfigurator;
    private readonly NativeChatFileManager _nativeChatFileManager;

    private WebView2 webView;
    private bool hasWebView2Runtime = false;

    private DispatcherTimer _timerCheckForegroundFocus;
    private DispatcherTimer _timerCheckWebView2Install;
    private int _timerTick = 0;

    [DllImport("user32.dll")]
    static extern IntPtr GetForegroundWindow();

    Thickness noBorderThickness = new Thickness(0);
    Thickness borderThickness = new Thickness(4);
    int cOpacity = 0;

    private bool _hiddenBorders = false;
    public WindowDisplayMode CurrentDisplayMode = WindowDisplayMode.Setup;

    JsCallbackFunctions jsCallbackFunctions;
    List<BrowserWindow> windows = new List<BrowserWindow>();
    private Chat _currentChat;
    private KickChatReader _kickChat;
    private Button _closeButton;

    private bool _isShowingRepairPrompt = false;

    // The page load in progress or on screen, so a late check can tell if its page is still there.
    private ulong _currentNavigationId = 0;
    private bool _nativeChatReady = false;

    public MainWindow(
        IServiceProvider serviceProvider, 
        ILogger<MainWindow> logger, 
        TwitchService twitchService,
        WebViewConfigurator webViewConfigurator,
        NativeChatFileManager nativeChatFileManager)
    {
        InitializeComponent();
        DataContext = this;

        _serviceProvider = serviceProvider ?? throw new ArgumentNullException(nameof(serviceProvider));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _twitchService = twitchService ?? throw new ArgumentNullException(nameof(twitchService));
        _twitchService.ChannelPointsRewardRedeemed += OnChannelPointsRewardRedeemed;
        _webViewConfigurator = webViewConfigurator ?? throw new ArgumentNullException(nameof(webViewConfigurator));
        _nativeChatFileManager = nativeChatFileManager ?? throw new ArgumentNullException(nameof(nativeChatFileManager));

        _currentChat = new CustomURLChat(ChatTypes.CustomURL); // TODO: initializing here needed?

        Growl.GrowlMessageRequested += HandleGrowlMessage;

        App.Settings.Tracker.Configure<MainWindow>()
            .Id(w => w.GetType().Name + "_State", null, false)
            .Properties(w => new { w.Top, w.Width, w.Height, w.Left, w.WindowState })
            .PersistOn(nameof(Window.Closing))
            .StopTrackingOn(nameof(Window.Closing));
        App.Settings.Tracker.Track(this);

        _timerTick = 0;
        _timerCheckForegroundFocus = new DispatcherTimer();
        _timerCheckForegroundFocus.Interval = TimeSpan.FromSeconds(1);
        _timerCheckForegroundFocus.Tick += _timer_Tick;
        _timerCheckForegroundFocus.Start();

        SetupOrReplaceHotkeys();
        //SettingsWindow.SettingsWindowActive += OnSettingsWindowActive;

        InitializeWebViewAsync();
    }

    private void OnChannelPointsRewardRedeemed(object sender, TwitchLib.EventSub.Websockets.Core.EventArgs.Channel.ChannelPointsCustomRewardRedemptionArgs e)
    {
        _logger.LogInformation("Channel Points Reward Redeemed");

        var payloadEvent = e.Notification.Payload.Event;

        _logger.LogInformation($"{payloadEvent.UserName} redeemed '{payloadEvent.Reward.Title}' ({payloadEvent.Reward.Cost} points)");
        PushNewChatMessageDispatcherInvoke(
            $"redeemed '{payloadEvent.Reward.Title}' ({payloadEvent.Reward.Cost} points)",
            payloadEvent.UserName, "#a1b3c4");

        if (!string.IsNullOrEmpty(payloadEvent.UserInput))
        {
            PushNewChatMessageDispatcherInvoke(
                $"{payloadEvent.UserInput}", 
                payloadEvent.UserName, "#a1b3c4");
        }
    }

    private void SetupOrReplaceHotkeys()
    {
        HotkeyManager.Current.Remove("ToggleBorders");
        HotkeyManager.Current.Remove("ToggleInteraction");
        HotkeyManager.Current.Remove("BringToTopTimer");

        menuItemToggleBorders.Header = "Toggle Borders";
        menuItemToggleInteractable.Header = "Toggle Interactable";
        menuItemBringToTop.Header = "Bring to Top";

        if (App.Settings.GeneralSettings.ToggleBordersHotkey != null)
        {
            if (App.Settings.GeneralSettings.ToggleBordersHotkey.Key != Key.None)
            {
                try
                {
                    HotkeyManager.Current.AddOrReplace(
                        "ToggleBorders",
                        App.Settings.GeneralSettings.ToggleBordersHotkey.Key,
                        App.Settings.GeneralSettings.ToggleBordersHotkey.Modifiers,
                        OnHotKeyToggleBorders);

                    menuItemToggleBorders.Header = $"Toggle Borders ({App.Settings.GeneralSettings.ToggleBordersHotkey.ToString()})";
                }
                catch (Exception)
                { }
            }
        }

        if (App.Settings.GeneralSettings.ToggleInteractableHotkey != null)
        {
            if (App.Settings.GeneralSettings.ToggleInteractableHotkey.Key != Key.None)
            {
                try
                {
                    HotkeyManager.Current.AddOrReplace(
                        "ToggleInteraction",
                        App.Settings.GeneralSettings.ToggleInteractableHotkey.Key,
                        App.Settings.GeneralSettings.ToggleInteractableHotkey.Modifiers,
                        OnHotKeyToggleInteraction);

                    menuItemToggleInteractable.Header = $"Toggle Interactable ({App.Settings.GeneralSettings.ToggleInteractableHotkey.ToString()})";
                }
                catch (Exception)
                { }
            }
        }

        if (App.Settings.GeneralSettings.BringToTopHotkey != null)
        {
            if (App.Settings.GeneralSettings.BringToTopHotkey.Key != Key.None)
            {
                try
                {
                    HotkeyManager.Current.AddOrReplace(
                        "BringToTopTimer",
                        App.Settings.GeneralSettings.BringToTopHotkey.Key,
                        App.Settings.GeneralSettings.BringToTopHotkey.Modifiers,
                        OnHotKeyBringToTopTimer);
                    menuItemBringToTop.Header = $"Bring to Top ({App.Settings.GeneralSettings.BringToTopHotkey.ToString()})";
                }
                catch (Exception)
                { }
            }
        }
    }

    private void OnHotKeyToggleInteraction(object sender, HotkeyEventArgs e)
    {
        CurrentDisplayMode = CurrentDisplayMode == WindowDisplayMode.Setup
            ? WindowDisplayMode.Overlay
            : WindowDisplayMode.Setup;

        bool isInteractable = CurrentDisplayMode == WindowDisplayMode.Setup;
        SetInteractable(isInteractable);
        SetInteractableAllWindows(isInteractable);

        e.Handled = true;
    }

    private void SetInteractableAllWindows(bool isInteractable)
    {
        foreach (var window in this.windows)
        {
            window.SetInteractable(isInteractable);
        }
    }

    private void OnHotKeyBringToTopTimer(object sender, HotkeyEventArgs e)
    {
        StartCheckForegroundWindowTimer();
        e.Handled = true;
    }

    private void OnHotKeyToggleBorders(object sender, HotkeyEventArgs e)
    {
        ToggleBorderVisibility();
        e.Handled = true;
    }


    private void CheckWebView2Timer_Tick(object sender, EventArgs e)
    {
        string version = "";
        try
        {
            version = CoreWebView2Environment.GetAvailableBrowserVersionString();
        }
        catch
        {
            return;
        }

        if (string.IsNullOrEmpty(version))
            return;

        InitializeWebViewAsync();
    }

    private void ShowWebViewInstallUI()
    {
        hasWebView2Runtime = false;
        PlaceholderOverlay.Visibility = Visibility.Visible;
    }

    private async void InstallButton_Click(object sender, RoutedEventArgs e)
    {
        var installButton = sender as Button;
        installButton.IsEnabled = false; // Disable button to prevent multiple clicks
        installButton.Content = "Installing...";

        string installerPath = Path.Combine(AppContext.BaseDirectory, "MicrosoftEdgeWebview2Setup.exe");
        if (!File.Exists(installerPath))
        {
            MessageBox.Show("The WebView2 installer is missing. Please reinstall the application.", "Error");
            return;
        }

        try
        {
            // Run the installer and wait for it to finish.
            var process = Process.Start(new ProcessStartInfo(installerPath) { UseShellExecute = true });
            await process.WaitForExitAsync();

            installButton.Content = "Installation Complete";
            PlaceHolderOverlayText.Text = "WebView2 Runtime Installed Successfully! The app will refresh automatically after installation.";

            if (_timerCheckWebView2Install == null)
            {
                _timerCheckWebView2Install = new DispatcherTimer();
                _timerCheckWebView2Install.Interval = TimeSpan.FromSeconds(2.5);
                _timerCheckWebView2Install.Tick += CheckWebView2Timer_Tick;
                _timerCheckWebView2Install.Start();
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"An error occurred during installation: {ex.Message}\n{ex.InnerException}", "Installation Failed");
            installButton.IsEnabled = true;
            installButton.Content = "Install WebView2 Runtime";
        }
    }

    private void Hyperlink_RequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        ShellHelper.OpenUrl(e.Uri.AbsoluteUri);
        e.Handled = true;
    }

    private async void InitializeWebViewAsync()
    {
        try
        {
            string version = CoreWebView2Environment.GetAvailableBrowserVersionString();
            if (string.IsNullOrEmpty(version))
            {
                ShowWebViewInstallUI();
                return;
            }
        }
        catch (Exception)
        {
            ShowWebViewInstallUI();
            return;
        }

        hasWebView2Runtime = true;
        if (_timerCheckWebView2Install != null)
        {
            _timerCheckWebView2Install.Stop();
            _timerCheckWebView2Install.Tick -= CheckWebView2Timer_Tick;
            _timerCheckWebView2Install = null;
        }

        // Make sure the placeholder overlay is hidden
        PlaceholderOverlay.Visibility = Visibility.Collapsed;

        await SetupWebViewAsync();
    }

    private async Task SetupWebViewAsync()
    {
        try
        {
            // TODO: Setting for checking and repairing files if using NativeChat
            _nativeChatFileManager.EnsureFilesAreUpToDate();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to ensure NativeChat files are present.");
        }

        // Create and configure.
        webView = new WebView2
        {
            DefaultBackgroundColor = System.Drawing.Color.Transparent
        };

        CoreWebView2Environment cwv2Environment = await WebView2EnvironmentManager.GetEnvironmentAsync();

        // Add to visual tree.
        Grid.SetRow(webView, 1);
        Grid.SetRowSpan(webView, 1);
        Grid.SetZIndex(webView, 0);
        this.mainWindowGrid.Children.Add(webView);

        // Initialize and subscribe to events.
        await webView.EnsureCoreWebView2Async(cwv2Environment);

        webView.CoreWebView2InitializationCompleted += webView_CoreWebView2InitializationCompleted;
        webView.NavigationCompleted += webView_NavigationCompleted;
        webView.WebMessageReceived += webView_WebMessageReceived;
        webView.CoreWebView2.ProcessFailed += webView_CoreWebView2ProcessFailed;
        webView.CoreWebView2.NavigationStarting += webView_NavigationStarting;
        webView.CoreWebView2.NewWindowRequested += webView_NewWindowRequested;

        ApplyVirtualHostMappings(webView.CoreWebView2);
        webView.CoreWebView2.Profile.PreferredColorScheme = CoreWebView2PreferredColorScheme.Auto;

        // Finalize setup.
        // Not exposed to script: the main view can load any page the user configures,
        // so NativeChat asks for sounds with a "playSound" web message instead.
        this.jsCallbackFunctions = new JsCallbackFunctions();

        // Set Opacity, Zoom, sound, and load any custom windows.
        InitializeWindowProperties();

        SetupChatProvider();
    }

    private void ApplyVirtualHostMappings(CoreWebView2 core)
    {
        try
        {
            core.SetVirtualHostNameToFolderMapping(
                OverlayPathHelper.GetNativeChatHostname(),
                OverlayPathHelper.GetNativeChatPath(),
                CoreWebView2HostResourceAccessKind.DenyCors);
            core.SetVirtualHostNameToFolderMapping(MultichatProvider.Hostname,
                Path.Combine(AppContext.BaseDirectory, "browser"), CoreWebView2HostResourceAccessKind.DenyCors);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to set virtual host name to folder mapping for WebView2.");
            MessageBox.Show(this, $"An error occurred while configuring the web environment:\n{ex.Message}", "Configuration Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void webView_CoreWebView2ProcessFailed(object sender, CoreWebView2ProcessFailedEventArgs e)
    {
        Debug.WriteLine($"WebView2 process failed: {e.ProcessFailedKind}, Reason: {e.Reason}");

        // It's safest to perform UI updates and re-initialization on the UI thread.
        await Dispatcher.InvokeAsync(async () =>
        {
            // Drop any pending check for the page that just crashed.
            _currentNavigationId = 0;

            MessageBox.Show($"The web component crashed and will now be reloaded.\n'{e.ProcessFailedKind}' Reason: '{e.Reason}'", "WebView2 Error", MessageBoxButton.OK, MessageBoxImage.Error);

            StopKickChat();

            // --- Clean up the FAILED instance ---
            // Remove the control from the visual tree.
            this.mainWindowGrid.Children.Remove(webView);

            // Dispose of it to release resources.
            webView.Dispose();
            webView = null;

            // --- Re-create a NEW instance ---
            try
            {
                // This method should now create a new WebView2, subscribe its events,
                // and add it to the grid. And re-open the widgets.
                await SetupWebViewAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Fatal error: Could not recover the WebView2 component. {ex.Message} The application will now close.", "Recovery Failed", MessageBoxButton.OK, MessageBoxImage.Stop);
                Application.Current.Shutdown();
            }
        });
    }

    private void webView_CoreWebView2InitializationCompleted(object sender, CoreWebView2InitializationCompletedEventArgs e)
    {
        if (!e.IsSuccess)
        {
            MessageBox.Show(GetWindow(this), "Failed to initialize WebView2:\n" + e.InitializationException.ToString(), "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void _timer_Tick(object sender, EventArgs e)
    {
        CheckForegroundWindow();

        _timerTick += 1;
        if (_timerTick >= 3)
        {
            _timerCheckForegroundFocus.Stop();
        }
    }

    private void StartCheckForegroundWindowTimer()
    {
        _timerCheckForegroundFocus.Stop();
        _timerTick = 0;
        _timerCheckForegroundFocus.Start();
    }

    private void CheckForegroundWindow()
    {
        IntPtr foregroundWindow = GetForegroundWindow();
        var hwnd = new WindowInteropHelper(this).Handle;

        foreach (BrowserWindow win in this.windows)
            win.SetTopMost(true);

        if (foregroundWindow != hwnd)
            WindowHelper.SetWindowPosTopMost(hwnd);
    }

    public void ProcessCommandLineArgs(string[] args)
    {
        // Check if the command is our special "show window" command
        if (args.Length > 0 && args[0] == IpcManager.ShowWindowCommand) {
            Title = "[MainWindow]";
            CheckForegroundWindow();
            return;
        }

        foreach (var arg in args)
        {
            switch (arg.ToLower())
            {
                case "/toggleborders":
                    ToggleBorderVisibility();
                    break;
                case "/settings":
                    ShowSettingsWindow();
                    break;
                case "/resetwindow":
                    ResetWindowPosition();

                    if (MessageBox.Show("Show settings folder?", "Settings Folder", MessageBoxButton.YesNo, MessageBoxImage.Question)
                        == MessageBoxResult.Yes)
                    {
                        OpenSettingsFolder();
                    }
                    break;
            }
        }
    }

    public void SetInteractable(bool interactable)
    {
        this.Dispatcher.Invoke(() =>
        {
            this.webView.Focusable = interactable;
        });

        CurrentDisplayMode = interactable ? WindowDisplayMode.Setup : WindowDisplayMode.Overlay;
        var hwnd = new WindowInteropHelper(this).Handle;

        if (interactable)
        {
            WindowHelper.SetWindowExDefault(hwnd);
            this.AppTitleBar.Visibility = Visibility.Visible;

            this.Topmost = false;
            this.Activate();
            this.Topmost = true;

            if (this.cOpacity <= 0)
                this.overlay.Opacity = 0.01;
        }
        else
        {
            WindowHelper.SetWindowExTransparent(hwnd);
            this.AppTitleBar.Visibility = Visibility.Collapsed;

            if (this.cOpacity <= 0)
                this.overlay.Opacity = 0;
        }

        CheckForegroundWindow();
        StartCheckForegroundWindowTimer();
    }

    public void drawBorders()
    {
        this.ShowInTaskbar = true;
        SetInteractable(App.Settings.GeneralSettings.AllowInteraction);

        var hwnd = new WindowInteropHelper(this).Handle;
        WindowHelper.SetWindowExDefault(hwnd);

        // show minimize, maximize, and close buttons
        //btnHide.Visibility = Visibility.Visible;
        //btnSettings.Visibility = Visibility.Visible;
        SetCloseButtonVisibility(true);

        this.AppTitleBar.Visibility = Visibility.Visible;
        this.FooterBar.Visibility = Visibility.Visible;
        this.webView.SetValue(Grid.RowSpanProperty, 1);
        this.BorderBrush = Brushes.Black;
        this.BorderThickness = this.borderThickness;
        this.ResizeMode = ResizeMode.CanResizeWithGrip;

        _hiddenBorders = false;

        this.Topmost = false;
        this.Activate();
        this.Topmost = true;

        CheckForegroundWindow();
    }

    public void hideBorders()
    {
        if (App.Settings.GeneralSettings.HideTaskbarIcon)
            this.ShowInTaskbar = false;

        // Prevent interaction with the browser
        SetInteractable(false);

        // hide minimize, maximize, and close buttons
        //btnHide.Visibility = Visibility.Hidden;
        //btnSettings.Visibility = Visibility.Hidden;
        SetCloseButtonVisibility(false);

        this.AppTitleBar.Visibility = Visibility.Collapsed;
        this.FooterBar.Visibility = Visibility.Collapsed;
        this.webView.SetValue(Grid.RowSpanProperty, 2);
        this.BorderBrush = Brushes.Transparent;
        this.BorderThickness = this.noBorderThickness;
        this.ResizeMode = System.Windows.ResizeMode.NoResize;

        this.WindowStyle = WindowStyle.None;
        this.Background = Brushes.Transparent;

        _hiddenBorders = true;

        this.Topmost = false;
        this.Activate();
        this.Topmost = true;

        CheckForegroundWindow();
    }

    public void ToggleBorderVisibility()
    {
        if (!hasWebView2Runtime) return;

        if (_hiddenBorders)
            DrawBordersForAllWindows();
        else
            HideBordersForAllWindows();
    }

    public void DrawBordersForAllWindows()
    {
        drawBorders();
        foreach (BrowserWindow win in this.windows)
            win.drawBorders();
    }

    public void HideBordersForAllWindows()
    {
        hideBorders();
        foreach (BrowserWindow win in this.windows)
            win.hideBorders();
    }

    public void ResetWindowPosition()
    {
        this.ResetWindowState();
        foreach (BrowserWindow win in this.windows)
            win.ResetWindowState();
    }

    public void ResetWindowState()
    {
        drawBorders();
        this.WindowState = WindowState.Normal;
        this.Left = 10;
        this.Top = 10;
        this.Height = 500;
        this.Width = 320;
    }

    public async Task ClearWebViewCache()
    {
        // Ensure the CoreWebView2 has been initialized
        if (this.webView != null && this.webView.CoreWebView2 != null)
        {
            // Clear the browser cache. You can add other data types to clear if needed.
            await this.webView.CoreWebView2.Profile.ClearBrowsingDataAsync();
        }
    }

    private async void NavigateToUrl(string url)
    {
        try
        {
            await this.ClearWebViewCache();
            this.webView.CoreWebView2.Navigate(url);
        }
        catch (Exception ex)
        {
            string urlStatus = string.IsNullOrEmpty(url) ? "<Empty>" : url;
            _logger.LogError(ex, "Failed to navigate to custom chat URL: " + urlStatus);
            MessageBox.Show($"Cannot navigate to that URL.\nError:{ex.Message}\nUrl: '{urlStatus}'", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void SetChatAddress(string chatChannel)
    {
        string username = chatChannel;
        if (chatChannel.Contains("/"))
            username = chatChannel.Split('/').Last();

        string fade = App.Settings.GeneralSettings.FadeTime;
        if (!App.Settings.GeneralSettings.FadeChat) { fade = "false"; }

        string theme = string.Empty;
        if ((App.Settings.GeneralSettings.ThemeIndex >= 0) && (App.Settings.GeneralSettings.ThemeIndex < KapChat.Themes.Count))
            theme = KapChat.Themes[App.Settings.GeneralSettings.ThemeIndex];

        string url = @"https://nightdev.com/hosted/obschat/?";
        url += @"theme=" + theme;
        url += @"&channel=" + username;
        url += @"&fade=" + fade;
        url += @"&bot_activity=" + (!App.Settings.GeneralSettings.BlockBotActivity).ToString();
        url += @"&prevent_clipping=false";

        NavigateToUrl(url);
    }

    public void ShowInputFadeDialogBox()
    {
        Input_Fade inputDialog = new Input_Fade();
        if (inputDialog.ShowDialog() == true)
        {
            string fadeTime = inputDialog.Channel;
            int fadeTimeInt = 0;

            int.TryParse(fadeTime, out fadeTimeInt);

            App.Settings.GeneralSettings.FadeChat = (fadeTimeInt > 0);
            App.Settings.GeneralSettings.FadeTime = fadeTime;
        }
    }

    public void ExitApplication()
    {
        App.IsShuttingDown = true;
        Application.Current.Shutdown();

        // Removing the 'are you sure' for now
        /*if (App.Settings.GeneralSettings.ConfirmClose)
        {
            var msgBoxResult = MessageBox.Show("Sure you want to exit the application?", "Exit",
                                                MessageBoxButton.YesNo,
                                                MessageBoxImage.Question,
                                                MessageBoxResult.No,
                                                MessageBoxOptions.DefaultDesktopOnly);
            if (msgBoxResult == MessageBoxResult.Yes)
            {
                System.Windows.Application.Current.Shutdown();
            }
        }
        else
        {
            System.Windows.Application.Current.Shutdown();
        }*/
        //SystemCommands.CloseWindow(this);
    }

    private void MenuItem_ToggleBorderVisible(object sender, RoutedEventArgs e)
    {
        if (!hasWebView2Runtime) return;

        foreach (BrowserWindow window in this.windows)
        {
            if (window != null)
            {
                if (this._hiddenBorders)
                    window.drawBorders();
                else
                    window.hideBorders();
            }
        }
        ToggleBorderVisibility();
    }

    private void MenuItem_ShowSettings(object sender, RoutedEventArgs e)
    {
        if (!hasWebView2Runtime) return;
        ShowSettingsWindow();
    }

    private void MenuItem_VisitWebsite(object sender, RoutedEventArgs e)
    {
        ShellHelper.OpenUrl("https://github.com/baffler/Transparent-Twitch-Chat-Overlay/releases/latest");
        e.Handled = true;
    }

    private void MenuItem_CheckForUpdates(object sender, RoutedEventArgs e)
    {
        _ = CheckForUpdateAsync(notifyIfNoUpdate: true);
    }

    private void btnHide_Click(object sender, RoutedEventArgs e)
    {
        if (!hasWebView2Runtime) return;
        hideBorders();
    }

    private void MenuItem_ZoomIn(object sender, RoutedEventArgs e)
    {
        if (!hasWebView2Runtime) return;

        if (App.Settings.GeneralSettings.ZoomLevel < 4.0)
        {
            SetZoomFactor(App.Settings.GeneralSettings.ZoomLevel + 0.1);
            App.Settings.GeneralSettings.ZoomLevel = this.webView.ZoomFactor;
        }
    }

    private void MenuItem_ZoomOut(object sender, RoutedEventArgs e)
    {
        if (!hasWebView2Runtime) return;

        if (App.Settings.GeneralSettings.ZoomLevel > 0.1)
        {
            SetZoomFactor(App.Settings.GeneralSettings.ZoomLevel - 0.1);
            App.Settings.GeneralSettings.ZoomLevel = this.webView.ZoomFactor;
        }
    }

    private void MenuItem_ZoomReset(object sender, RoutedEventArgs e)
    {
        if (!hasWebView2Runtime) return;
        SetZoomFactor(1);
        App.Settings.GeneralSettings.ZoomLevel = 1;
    }

    private void SetZoomFactor(double zoom)
    {
        if (zoom <= 0.1) zoom = 0.1;
        if (zoom > 4) zoom = 4;

        this.webView.ZoomFactor = zoom;
        App.Settings.GeneralSettings.ZoomLevel = zoom;
    }

    private void webView_NavigationStarting(object sender, CoreWebView2NavigationStartingEventArgs e)
    {
        // In NativeChat mode the main view should only ever show NativeChat (or the local repair page).
        // Anything else would receive the messages meant for NativeChat, so send it to the browser.
        if (App.Settings.GeneralSettings.ChatType != (int)ChatTypes.NativeChat ||
            OverlayPathHelper.IsNativeChatUri(e.Uri) ||
            IsLocalHostPage(e.Uri) ||
            string.Equals(e.Uri, new Uri(LocalHtmlHelper.GetIndexHtmlPath()).AbsoluteUri, StringComparison.OrdinalIgnoreCase))
        {
            _currentNavigationId = e.NavigationId;
            _nativeChatReady = false;
            if (OverlayPathHelper.IsNativeChatUri(e.Uri))
                _isShowingRepairPrompt = false;
            return;
        }

        e.Cancel = true;
        ShellHelper.OpenWebLinkFromPage(e.Uri);
    }

    // Pages the app generates itself with NavigateToString (e.g. the repair prompt).
    private static bool IsLocalHostPage(string uri)
    {
        return uri.StartsWith("about:", StringComparison.OrdinalIgnoreCase) ||
               uri.StartsWith("data:", StringComparison.OrdinalIgnoreCase);
    }

    private void webView_NewWindowRequested(object sender, CoreWebView2NewWindowRequestedEventArgs e)
    {
        // Keep NativeChat popups out of the app; other chat types keep WebView2's default popup behavior.
        if (App.Settings.GeneralSettings.ChatType != (int)ChatTypes.NativeChat)
            return;

        e.Handled = true;
        ShellHelper.OpenWebLinkFromPage(e.Uri);
    }

    private async void webView_NavigationCompleted(object sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        if (!e.IsSuccess)
        {
            // Not failures: a link NavigationStarting sent to the browser, or a load replaced by a newer one.
            if (e.WebErrorStatus is CoreWebView2WebErrorStatus.OperationCanceled
                or CoreWebView2WebErrorStatus.ConnectionAborted)
            {
                return;
            }

            Console.WriteLine("webView_NavigationCompleted: (Unsuccessful) " + e.WebErrorStatus.ToString());

            var chatType = (ChatTypes)App.Settings.GeneralSettings.ChatType;

            if (chatType == ChatTypes.NativeChat && !_isShowingRepairPrompt)
            {
                ShowNativeChatProblem(
                    "Chat Files Missing",
                    "The local chat files appear to be missing or corrupted.");
            }

            return;
        }

        Console.WriteLine("Navigation completed: " + e.HttpStatusCode);

        // Set UI-specific properties
        this.webView.Dispatcher.Invoke(() => SetZoomFactor(App.Settings.GeneralSettings.ZoomLevel));
        if (App.Settings.GeneralSettings.ChatType == (int)ChatTypes.Multichat &&
            webView.Source?.AbsoluteUri == MultichatProvider.OverlayUrl)
        {
            await StartMultichatAsync();
            return;
        }

        // Configuration for the current chat type
        await _webViewConfigurator.ConfigureAsync(webView.CoreWebView2);

        await CheckNativeChatStartedAsync();
    }

    /// <summary>
    /// NativeChat says when it's ready. If it never does, its scripts didn't run,
    /// so show that instead of leaving an empty transparent window.
    /// </summary>
    private async Task CheckNativeChatStartedAsync()
    {
        if (App.Settings.GeneralSettings.ChatType != (int)ChatTypes.NativeChat ||
            !OverlayPathHelper.IsNativeChatUri(webView.CoreWebView2.Source))
        {
            return;
        }

        ulong navigationId = _currentNavigationId;
        await Task.Delay(TimeSpan.FromSeconds(10));

        if (navigationId != _currentNavigationId || _nativeChatReady)
            return;

        _logger.LogError("NativeChat loaded but never reported that it was ready.");
        ShowNativeChatProblem(
            "Chat Didn't Start",
            "The chat page loaded but isn't responding. Its files may be damaged.");
    }

    /// <summary>
    /// Replaces the chat with a message and a button that restores the default chat files.
    /// </summary>
    private void ShowNativeChatProblem(string title, string message)
    {
        _isShowingRepairPrompt = true;

        string errorHtml = $@"
            <!DOCTYPE html>
            <html>
            <head>
                <style>
                    body {{ background-color: #18181b; color: #efeff1; font-family: 'Segoe UI', Tahoma, Geneva, Verdana, sans-serif; display: flex; flex-direction: column; align-items: center; justify-content: center; height: 100vh; margin: 0; text-align: center; }}
                    h2 {{ margin-bottom: 5px; }}
                    p {{ color: #adadb8; margin-bottom: 25px; }}
                    button {{ background-color: #9146FF; color: white; border: none; padding: 12px 24px; font-size: 16px; font-weight: bold; border-radius: 4px; cursor: pointer; transition: background-color 0.2s; }}
                    button:hover {{ background-color: #772ce8; }}
                </style>
            </head>
            <body>
                <h2>{WebUtility.HtmlEncode(title)}</h2>
                <p>{WebUtility.HtmlEncode(message)}</p>
                <button onclick=""window.chrome.webview.postMessage('RepairRequested')"">Restore Default Files</button>
            </body>
            </html>";

        webView.CoreWebView2.NavigateToString(errorHtml);
    }

    private void RestoreNativeChatFiles()
    {
        try
        {
            _nativeChatFileManager.ForceRestoreDefaults();
            MessageBox.Show(this,
                "NativeChat files have been restored to defaults.",
                "Restore Complete",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            if (App.Settings.GeneralSettings.ChatType == (int)ChatTypes.NativeChat)
                SetupChatProvider();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to restore NativeChat defaults.");
            MessageBox.Show(this,
                $"Failed to restore NativeChat files:\n{ex.Message}",
                "Error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private async void webView_WebMessageReceived(object sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (App.Settings.GeneralSettings.ChatType == (int)ChatTypes.Multichat &&
            e.Source == MultichatProvider.OverlayUrl && webView.Source?.AbsoluteUri == MultichatProvider.OverlayUrl)
        {
            var message = e.TryGetWebMessageAsString();
            if (message == "multichat:message")
            {
                if (!string.IsNullOrEmpty(jsCallbackFunctions.MediaFile))
                    jsCallbackFunctions.playSound();
            }
            else
            {
                var status = message?.Split(':', 3);
                if (status?.Length == 3 && status[0] == "multichat")
                    App.MultichatStatus.Set(status[1], status[2]);
            }
            return;
        }

        if (App.Settings.GeneralSettings.ChatType == (int)ChatTypes.TwitchPopout)
        {
            try
            {
                var message = e.TryGetWebMessageAsString();
                Debug.WriteLine(message);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
        }
        else if (App.Settings.GeneralSettings.ChatType == (int)ChatTypes.KapChat)
        {
            // The injected KapChat wrapper can only ask for the notification sound.
            if (Uri.TryCreate(e.Source, UriKind.Absolute, out Uri source) &&
                source.Scheme == Uri.UriSchemeHttps &&
                string.Equals(source.Host, "nightdev.com", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    using var document = JsonDocument.Parse(e.WebMessageAsJson);
                    if (document.RootElement.ValueKind == JsonValueKind.Object &&
                        document.RootElement.TryGetProperty("type", out JsonElement typeElement) &&
                        typeElement.GetString() == "playSound")
                    {
                        this.jsCallbackFunctions?.playSound();
                    }
                }
                catch (JsonException) { }
            }
        }
        else if (App.Settings.GeneralSettings.ChatType == (int)ChatTypes.NativeChat)
        {
            string json = e.WebMessageAsJson;
            if (string.IsNullOrWhiteSpace(json))
                return;

            bool fromNativeChat = OverlayPathHelper.IsNativeChatUri(e.Source);
            bool fromRepairPage = _isShowingRepairPrompt && IsLocalHostPage(e.Source);

            if (!fromNativeChat && !fromRepairPage)
            {
                _logger.LogWarning("Ignored a web message from an untrusted page.");
                return;
            }

            try
            {
                using var document = JsonDocument.Parse(json);
                JsonElement root = document.RootElement;

                if (root.ValueKind == JsonValueKind.String)
                {
                    string message = root.GetString() ?? string.Empty;
                    if (message == "RepairRequested" && fromRepairPage)
                    {
                        // Loads the chat again if the restore worked; otherwise the prompt stays up.
                        RestoreNativeChatFiles();
                    }

                    return;
                }

                // Everything below is only accepted from NativeChat itself.
                if (!fromNativeChat)
                    return;

                if (root.ValueKind == JsonValueKind.Object &&
                    root.TryGetProperty("type", out JsonElement typeElement))
                {
                    string type = typeElement.GetString() ?? string.Empty;
                    if (type == "playSound")
                    {
                        this.jsCallbackFunctions?.playSound();
                        return;
                    }

                    if (type == "twitchApi")
                    {
                        await NativeChatProvider.HandleTwitchApiRequestAsync(webView.CoreWebView2, root);
                        return;
                    }

                    if (type == "NativeChatReady")
                    {
                        int protocolVersion = root.TryGetProperty("protocolVersion", out JsonElement protocolElement)
                            ? protocolElement.GetInt32()
                            : 0;

                        if (protocolVersion != NativeChatFileManager.SupportedProtocolVersion)
                        {
                            _logger.LogError(
                                "NativeChat uses protocol {ProtocolVersion}, but this app needs {SupportedVersion}.",
                                protocolVersion, NativeChatFileManager.SupportedProtocolVersion);
                            ShowNativeChatProblem(
                                "Chat Files Don't Match",
                                "The chat files are from a different version of the app, so chat can't start.");
                            return;
                        }

                        _nativeChatReady = true;
                        await new NativeChatProvider().ConfigureAsync(webView.CoreWebView2);
                        return;
                    }
                }

                jChatConfig config = JsonSerializer.Deserialize<jChatConfig>(json);

                if (config != null)
                {
                    Dispatcher.Invoke(() =>
                    {
                        this.Title = $"Chat Overlay for {config.Channel}";
                    });
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not handle NativeChat web message.");
            }
        }
    }

    public void OpenSettingsFolder()
    {
        string folderPath = (App.Settings.Tracker.Store as Jot.Storage.JsonFileStore).FolderPath;
        ShellHelper.OpenFolder(folderPath);
    }

    public void CreateNewWindow(string URL, string displayName, string CustomCSS, bool allowInteraction)
    {
        if (string.IsNullOrEmpty(URL))
        {
            MessageBox.Show("Empty or Invalid URL.", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        if (App.Settings.GeneralSettings.CustomWindows.Contains(URL))
        {
            MessageBox.Show("That URL already exists as a window.", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        else
        {
            App.Settings.GeneralSettings.CustomWindows.Add(URL);
            Debug.WriteLine("Creating new window with URL: " + URL);
            Debug.WriteLine("Custom CSS: " + CustomCSS);
            OpenNewCustomWindow(URL, displayName, CustomCSS, allowInteraction);
        }
    }

    private void CreateNewWindowDialog(Window? owner = null)
    {
        if (!hasWebView2Runtime) return;
        Input_Custom inputDialog = new Input_Custom();
        inputDialog.Owner = owner;

        if (inputDialog.ShowDialog() == true)
        {
            CreateNewWindow(inputDialog.Url, inputDialog.DisplayName, inputDialog.CustomCSS, inputDialog.AllowInteraction);
        }
    }

    private void MenuItem_ClickNewWindow(object sender, RoutedEventArgs e)
    {
        if (!hasWebView2Runtime) return;
        CreateNewWindowDialog();
    }

    private string GetSoundClipsFolder()
    {
        string path = App.Settings.GeneralSettings.SoundClipsFolder;

        string baseDirectory = AppContext.BaseDirectory;
        string defaultAssetsPath = Path.Combine(baseDirectory, "assets");

        if (path == "Default" || !Directory.Exists(path))
        {
            path = defaultAssetsPath;
        }

        if (!Directory.Exists(path))
        {
            try
            {
                Directory.CreateDirectory(path);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Failed to create directory '{path}': {ex.Message}");
                // Handle the error appropriately, maybe fall back to a known good path or show a message
            }
        }

        Debug.WriteLine($"Sound Clips Folder: '{path}'");

        return path;
    }

    private void ShowSettingsWindow()
    {
        if (!hasWebView2Runtime)
        {
            if (
            MessageBox.Show(
                            "Please download and install the WebView2 Runtime to use this app.\nRestart this app after you install.",
                            "WebView2 Runtime Required",
                            MessageBoxButton.OK, MessageBoxImage.Error
                            )
                == MessageBoxResult.OK)
            {
                ShellHelper.OpenUrl("https://go.microsoft.com/fwlink/p/?LinkId=2124703");
            }

            return;
        }

        // Disable hotkeys while settings window is open
        HotkeyManager.Current.IsEnabled = false;

        var settingsWindow = _serviceProvider.GetRequiredService<SettingsWindow>();

        settingsWindow.CreateWidgetRequested += (window) => {
            CreateNewWindowDialog(window);
        };

        settingsWindow.CheckForUpdateRequested += () => {
            _ = CheckForUpdateAsync(notifyIfNoUpdate: true, settingsWindow);
        };

        settingsWindow.RestoreNativeChatDefaultsRequested += RestoreNativeChatFiles;

        // Settings were saved
        if (settingsWindow.ShowDialog() == true)
        {
            if (Enum.IsDefined(typeof(ChatTypes), App.Settings.GeneralSettings.ChatType))
            {
                var chatType = (ChatTypes)App.Settings.GeneralSettings.ChatType;

                SetupChatProvider();

                /*
                if (!App.Settings.GeneralSettings.RedemptionsEnabled)
                                _twitchService.DisableEventSub(); 
                if (App.Settings.GeneralSettings.ChatNotificationSound.ToLower() == "none")
                    this.jsCallbackFunctions.MediaFile = string.Empty;
                else
                {
                    string file = Path.Combine(GetSoundClipsFolder(), App.Settings.GeneralSettings.ChatNotificationSound);
                    if (File.Exists(file))
                    {
                        this.jsCallbackFunctions.OnAudioDeviceChanged();
                        this.jsCallbackFunctions.MediaFile = file;
                    }
                    else
                    {
                        this.jsCallbackFunctions.MediaFile = string.Empty;
                    }
                }*/
            }

            this.taskbarControl.Visibility = Visibility.Visible;
            this.ShowInTaskbar = !App.Settings.GeneralSettings.HideTaskbarIcon;

            if (!this._hiddenBorders)
            {
                this.webView.Focusable = true;
                if (App.Settings.GeneralSettings.AllowInteraction)
                    SetInteractable(true);
            }

            SetupOrReplaceHotkeys();
            HotkeyManager.Current.IsEnabled = true;
        }
        else // Cancel changes and revert settings back
        {
            App.Settings.RevertChanges();
            HotkeyManager.Current.IsEnabled = true;
        }
    }

    private void OpenNewCustomWindow(string URL, string displayName, string CustomCSS, bool allowInteraction)
    {
        CustomWindow newWindow = new CustomWindow(this, URL, displayName, CustomCSS, allowInteraction);
        windows.Add(newWindow);
        newWindow.Show();
    }

    public void RemoveCustomWindow(string url)
    {
        if (App.Settings.GeneralSettings.CustomWindows.Contains(url))
        {
            App.Settings.GeneralSettings.CustomWindows.Remove(url);
        }
    }

    private void Window_Deactivated(object sender, EventArgs e)
    {
        Window window = (Window)sender;
        window.Topmost = true;
    }

    private void Window_PreviewLostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        Window window = (Window)sender;
        window.Topmost = true;
    }

    private void btnSettings_Click(object sender, RoutedEventArgs e)
    {
        Point screenPos = btnSettings.PointToScreen(new Point(0, btnSettings.ActualHeight));
        settingsBtnContextMenu.IsOpen = false;
        //settingsBtnContextMenu.PlacementTarget = this.btnSettings;
        settingsBtnContextMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.Absolute;
        settingsBtnContextMenu.HorizontalOffset = screenPos.X;
        settingsBtnContextMenu.VerticalOffset = screenPos.Y;
        settingsBtnContextMenu.IsOpen = true;
    }

    private void btnSettings_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        ShowSettingsWindow();
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        if (App.Settings.GeneralSettings.VersionTracker <= 0.95)
        {
            App.Settings.GeneralSettings.ZoomLevel = 1;
            App.Settings.GeneralSettings.VersionTracker = 0.96;
        }

        this.taskbarControl.Visibility = Visibility.Visible;

        try
        {
            var mainWindow = Application.Current.MainWindow;

            if (mainWindow != null)
            {
                var titleBarControl = mainWindow.FindChildByType<DependencyObject>("ModernWpf.Controls.Primitives.TitleBarControl");
                if (titleBarControl != null)
                {
                    _closeButton = titleBarControl.FindChild<Button>("CloseButton");
                }
            }
        }
        catch //(Exception ex)
        {
            //MessageBox.Show($"Failed to hide close button: {ex.Message}");
        }

        if (App.Settings.GeneralSettings.CheckForUpdates
            && (DateTime.Now.Date > App.Settings.GeneralSettings.LastUpdateCheck.Date))
        {
            _ = CheckForUpdateAsync();
        }
    }

    private void SetCloseButtonVisibility(bool isVisible)
    {
        if (_closeButton != null)
        {
            if (isVisible)
                _closeButton.Visibility = Visibility.Visible;
            else
                _closeButton.Visibility = Visibility.Collapsed;
        }
    }

    private async Task CheckForUpdateAsync(bool notifyIfNoUpdate = false, Window? owner = null)
    {
#if DEBUG
        var dialog = new UpdateDialog("1.1.0", "1.1.5");
        dialog.Owner = owner;
        dialog.ShowDialog();
        App.Settings.GeneralSettings.LastUpdateCheck = DateTime.Now;
#else
        _logger.LogInformation("Checking for updates...");

        var mgr = new UpdateManager(new GithubSource("https://github.com/baffler/Transparent-Twitch-Chat-Overlay", null, false));

        try
        {
            var newVersion = await mgr.CheckForUpdatesAsync();

            App.Settings.GeneralSettings.LastUpdateCheck = DateTime.Now;

            if (newVersion == null)
            {
                _logger.LogInformation("No updates available.");
                if (notifyIfNoUpdate)
                {
                    MessageBox.Show("You're up to date!", "No Updates", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                return; // no update available
            }

            string currentVersionStr = mgr.CurrentVersion?.ToString() ?? "0.0.0";
            string newVersionStr = newVersion.TargetFullRelease.Version.ToString();

            // Create and show the custom dialog
            var dialog = new UpdateDialog(currentVersionStr, newVersionStr, newVersion.TargetFullRelease);
            dialog.Owner = owner;

            // ShowDialog() pauses execution until the window is closed
            if (dialog.ShowDialog() == true)
            {
                // User clicked "Update Now"
                _logger.LogInformation($"Downloading and applying update to version {newVersionStr}...");
                await mgr.DownloadUpdatesAsync(newVersion);
                mgr.ApplyUpdatesAndRestart(newVersion);
            }
            else
            {
                // User clicked "Later" or closed the window.
                // Now, check if they want to disable future updates.
                if (dialog.ShouldDisableUpdates)
                {
                    _logger.LogInformation("User has disabled automatic update checks.");
                    App.Settings.GeneralSettings.CheckForUpdates = false;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking for updates (Outer Exception)");

            if (ex.InnerException != null)
            {
                _logger.LogError(ex.InnerException, "INNER EXCEPTION DETAILS");
            }

            // For debugging, show the full details in the message box
            string fullErrorDetails = ex.ToString();
            if (ex.InnerException != null)
            {
                fullErrorDetails += "\n\nINNER EXCEPTION:\n" + ex.InnerException.ToString();
            }

            MessageBox.Show("Error checking for updates:\n" + fullErrorDetails, 
                "Error while Checking for Update", MessageBoxButton.OK, MessageBoxImage.Error);
        }
#endif
    }

    private void webView_ContentLoading(object sender, Microsoft.Web.WebView2.Core.CoreWebView2ContentLoadingEventArgs e)
    {

    }

    private void InitializeWindowProperties()
    {
        // Set Opacity, Zoom, etc.
        if (App.Settings.GeneralSettings.ZoomLevel <= 0)
            App.Settings.GeneralSettings.ZoomLevel = 1;

        webView.DefaultBackgroundColor = System.Drawing.Color.Transparent;
        SetBackgroundOpacity(App.Settings.GeneralSettings.OpacityLevel);

        // Setup Notification Sound
        if (App.Settings.GeneralSettings.ChatNotificationSound.ToLower() != "none")
        {
            string file = Path.Combine(GetSoundClipsFolder(), App.Settings.GeneralSettings.ChatNotificationSound);
            this.jsCallbackFunctions.MediaFile = File.Exists(file) ? file : string.Empty;
        }

        // Open any custom windows
        if (App.Settings.GeneralSettings.CustomWindows != null)
        {
            // Using default values for CustomWindows, but it will load them from the settings once opened
            foreach (string url in App.Settings.GeneralSettings.CustomWindows)
                OpenNewCustomWindow(url, "", "", false);
        }

        // TODO: Temporary, remove this later on
        if (App.Settings.GeneralSettings.jChatURL.ToLower().Contains("giambaj.it"))
        {
            App.Settings.GeneralSettings.jChatURL = string.Empty;
        }
    }

    private async Task StartMultichatAsync()
    {
        StopKickChat();
        var settings = App.Settings.GeneralSettings;
        string file = Path.Combine(GetSoundClipsFolder(), settings.ChatNotificationSound ?? "None");
        jsCallbackFunctions.OnAudioDeviceChanged();
        jsCallbackFunctions.MediaFile = File.Exists(file) ? file : string.Empty;
        _twitchService.DisableEventSub();

        try
        {
            await new MultichatProvider().ConfigureAsync(webView.CoreWebView2);
            string kick = settings.MultichatKickUsername;
            if (!settings.MultichatKickEnabled || string.IsNullOrWhiteSpace(kick) ||
                !System.Text.RegularExpressions.Regex.IsMatch(kick, @"\A[a-z0-9_-]{1,64}\z") ||
                App.Settings.GeneralSettings.ChatType != (int)ChatTypes.Multichat ||
                webView.Source?.AbsoluteUri != MultichatProvider.OverlayUrl)
                return;

            _kickChat = new KickChatReader(kick,
                (state, detail) => _ = RunMultichatScriptAsync("kickStatus", state, detail),
                (username, message, history) => _ = RunMultichatScriptAsync("kickMessage", username, message, history));
            await _kickChat.StartAsync(webView.CoreWebView2.Environment, new WindowInteropHelper(this).Handle);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Unable to start Multichat");
            await RunMultichatScriptAsync("kickStatus", "error", "could not open the chat.");
        }
    }

    private async Task RunMultichatScriptAsync(string method, params object[] args)
    {
        if (App.Settings.GeneralSettings.ChatType != (int)ChatTypes.Multichat ||
            webView?.Source?.AbsoluteUri != MultichatProvider.OverlayUrl)
            return;
        try
        {
            await webView.CoreWebView2.ExecuteScriptAsync($"window.multichat?.{method}(...{JsonSerializer.Serialize(args)})");
        }
        catch (Exception ex) when (ex is InvalidOperationException or COMException)
        {
            _logger.LogDebug(ex, "Multichat browser is no longer available");
        }
    }

    private void StopKickChat()
    {
        _kickChat?.Dispose();
        _kickChat = null;
    }

    private void SetupChatProvider()
    {
        StopKickChat();
        App.MultichatStatus.Set("Twitch", "disabled");
        App.MultichatStatus.Set("Kick", "disabled");
        string localIndex = LocalHtmlHelper.GetIndexHtmlPath();
        bool success = false;
        try
        {
            var chatType = (ChatTypes)App.Settings.GeneralSettings.ChatType;

            // Use the factory to create the correct provider
            var chatProvider = ChatProviderFactory.Create(chatType);

            // Used to write redemptions and notices into chats that support it.
            // NativeChat gets them as a "hostMessage" web message instead (see TryShowNativeChatHostMessage).
            _currentChat = chatType == ChatTypes.KapChat
                ? new Chats.KapChat()
                : new CustomURLChat(chatType);

            // Get the navigation URI from the provider
            Uri navigationUri = chatProvider.GetNavigationUri();
            webView.CoreWebView2.Navigate(navigationUri.AbsoluteUri);
            success = true;
        }
        catch (NotSupportedException ex)
        {
            // Handle the case where the chat type isn't supported
            _logger.LogError(ex, "The selected chat type is not supported.");
            MessageBox.Show("The selected chat type is not supported.", "Error");
        }
        catch (UriFormatException ex)
        {
            // Handle invalid URLs, e.g., from the CustomURL setting
            _logger.LogError(ex, "Invalid URL format.");
            MessageBox.Show("The custom URL is invalid. Please check the settings.", "Error");
        }
        catch (Exception ex)
        {
            // Handle any other exceptions that may occur
            _logger.LogError(ex, "An unexpected error occurred while setting up the browser.");
            MessageBox.Show("An unexpected error occurred: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }

        if (!success)
        {
            // If we failed to navigate, load the local index file
            NavigateToUrl(new Uri(localIndex).AbsoluteUri);
        }
    }

    private void MenuItem_SettingsClick(object sender, RoutedEventArgs e)
    {
        ShowSettingsWindow();
    }

    private void MenuItem_Exit(object sender, RoutedEventArgs e)
    {
        ExitApplication();
    }

    private void MenuItem_ResetWindowClick(object sender, RoutedEventArgs e)
    {
        ResetWindowPosition();

        if (MessageBox.Show("Show settings folder?", "Settings Folder", MessageBoxButton.YesNo, MessageBoxImage.Question)
            == MessageBoxResult.Yes)
        {
            OpenSettingsFolder();
        }
    }

    private void SetBackgroundOpacity(int Opacity)
    {
        double Remap(int inputValue)
        {
            double outputValue = (inputValue - 0) * (1.0 - 0.0) / (255 - 0) + 0.0;
            return outputValue;
        }

        double remapped = Remap(Opacity);
        if (remapped <= 0)
        {
            if (this.CurrentDisplayMode == WindowDisplayMode.Setup)
                remapped = 0.01;
            else
                remapped = 0;
        }
        else if (remapped >= 1) remapped = 1;
        this.overlay.Opacity = remapped;
        this.FooterBar.Opacity = remapped;
    }

    private void MenuItem_IncOpacity(object sender, RoutedEventArgs e)
    {
        if (!hasWebView2Runtime) return;

        this.cOpacity += 15;
        if (this.cOpacity > 255) this.cOpacity = 255;
        App.Settings.GeneralSettings.OpacityLevel = (byte)this.cOpacity;
        //this.bgColor.Color = Color.FromArgb((byte)this.cOpacity, 0, 0, 0);
        SetBackgroundOpacity(this.cOpacity);
    }

    private void MenuItem_DecOpacity(object sender, RoutedEventArgs e)
    {
        if (!hasWebView2Runtime) return;

        this.cOpacity -= 15;
        if (this.cOpacity < 0) this.cOpacity = 0;
        App.Settings.GeneralSettings.OpacityLevel = (byte)this.cOpacity;
        //this.bgColor.Color = Color.FromArgb((byte)this.cOpacity, 0, 0, 0);
        SetBackgroundOpacity(this.cOpacity);
    }

    private void MenuItem_ResetOpacity(object sender, RoutedEventArgs e)
    {
        if (!hasWebView2Runtime) return;

        this.cOpacity = 0;
        App.Settings.GeneralSettings.OpacityLevel = 0;
        //this.bgColor.Color = Color.FromArgb(0, 0, 0, 0);
        SetBackgroundOpacity(this.cOpacity);
    }

    private void PushNewMessage(string message = "")
    {
        string js = this._currentChat.PushNewMessage(message);

        if (!string.IsNullOrEmpty(js))
        {
            this.webView.ExecuteScriptAsync(js);
        }
    }

    private void PushNewChatMessage(string message = "", string nick = "", string color = "")
    {
        //this.Browser1.Dispatcher.Invoke(new Action(() => { });

        string js = this._currentChat.PushNewChatMessage(message, nick, color);
        if (!string.IsNullOrEmpty(js))
            this.webView.ExecuteScriptAsync(js);
    }

    private void PushNewMessageDispatcherInvoke(string message = "")
    {
        string js = this._currentChat.PushNewMessage(message);

        if (!string.IsNullOrEmpty(js))
        {
            this.webView.Dispatcher.Invoke(() =>
            {
                this.webView.ExecuteScriptAsync(js);
            });
        }
    }

    private void PushNewChatMessageDispatcherInvoke(string message = "", string nick = "", string color = "")
    {
        if (TryShowNativeChatHostMessage(message, nick, color))
            return;

        string js = this._currentChat.PushNewChatMessage(message, nick, color);
        if (!string.IsNullOrEmpty(js))
        {
            this.webView.Dispatcher.Invoke(() =>
            {
                this.webView.ExecuteScriptAsync(js);
            });
        }
    }

    /*private void EventSubConnectedInit()
    {
        try
        {
            _isPubSubConnected = true;
            if (!string.IsNullOrEmpty(App.Settings.GeneralSettings.OAuthToken))
            {
                PushNewMessage("PubSub Service Connected");
                Debug.WriteLine("PubSub Service: SendTopics()");
                _pubSub.SendTopics(App.Settings.GeneralSettings.OAuthToken);
            }
            else
            {
                PushNewMessage("PubSub Service Connected, but no OAuth Token found. Try reconnecting your Twitch account in the settings.");
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"PubSubConnectedInit() Error: {ex.Message}");
        }
    }

    private void _pubSub_OnPubSubServiceError(object sender, OnPubSubServiceErrorArgs e)
    {
        PushNewMessageDispatcherInvoke($"PubSub Service Error: {e.Exception.Message}");
    }

    private void _pubSub_OnPubSubServiceClosed(object sender, EventArgs e)
    {
        _isPubSubConnected = false;
        PushNewMessageDispatcherInvoke("PubSub Service Closed");
    }

    private void _pubSub_OnListenResponse(object sender, OnListenResponseArgs e)
    {
        if (!e.Successful)
        {
            PushNewMessageDispatcherInvoke($"Failed to listen! Response: {e.Response.Error}");
        }
        else
            PushNewMessageDispatcherInvoke($"Success! Listening to topic: {e.Topic}");
    }

    private void _pubSub_OnChannelPointsRewardRedeemed(object sender, OnChannelPointsRewardRedeemedArgs e)
    {
        if (App.Settings.GeneralSettings.RedemptionsEnabled)
        {
            var redeem = e.RewardRedeemed.Redemption;

            PushNewChatMessageDispatcherInvoke(
                $"redeemed '{redeem.Reward.Title}' ({redeem.Reward.Cost} points)", // ~ {e.ChannelId}",
                redeem.User.DisplayName, "#a1b3c4");

            if (!string.IsNullOrEmpty(redeem.UserInput) && !string.IsNullOrWhiteSpace(redeem.UserInput))
            {
                PushNewChatMessageDispatcherInvoke($"\"{redeem.UserInput}\"", redeem.User.DisplayName, "#a1b3c4");
            }
    }*/

    private void MenuItem_DevToolsClick(object sender, RoutedEventArgs e)
    {
        if (!hasWebView2Runtime) return;

        this.webView.CoreWebView2.OpenDevToolsWindow();
    }

    private void MenuItem_BringToTopTimer(object sender, RoutedEventArgs e)
    {
        StartCheckForegroundWindowTimer();
    }

    private void MenuItem_ToggleInteractable(object sender, RoutedEventArgs e)
    {
        if (!hasWebView2Runtime) return;

        var isInteractable = !this.webView.Focusable;
        SetInteractable(isInteractable);
        SetInteractableAllWindows(isInteractable);
    }

    private void Window_Closed(object sender, EventArgs e)
    {
        StopKickChat();
        Growl.GrowlMessageRequested -= HandleGrowlMessage;

        if (!App.IsShuttingDown)
            ExitApplication();
    }

    private void HandleGrowlMessage(string message)
    {
        if (string.IsNullOrEmpty(message)) return;
        if (!hasWebView2Runtime) return;
        if (_currentChat == null) return;
        if (this.webView == null) return;

        if (TryShowNativeChatHostMessage(message))
            return;

        string js = _currentChat.PushNewMessage(message);

        if (!string.IsNullOrEmpty(js))
        {
            this.webView.Dispatcher.Invoke(() =>
            {
                this.webView.ExecuteScriptAsync(js);
            });
        }
    }

    /// <summary>
    /// In NativeChat mode, shows a redemption or notice through the host protocol.
    /// Returns false for other chat types so the caller can use the script-based path.
    /// Safe to call from any thread.
    /// </summary>
    private bool TryShowNativeChatHostMessage(string message, string nick = "", string color = "")
    {
        if (App.Settings.GeneralSettings.ChatType != (int)ChatTypes.NativeChat)
            return false;

        this.Dispatcher.Invoke(() =>
        {
            if (this.webView?.CoreWebView2 != null)
                NativeChatProvider.PostHostMessage(this.webView.CoreWebView2, message, nick, color);
        });
        return true;
    }

    public void SetTopMost(bool topMost)
    {
        if (this.WindowState == WindowState.Minimized)
        {
            this.WindowState = WindowState.Normal;
        }

        var hwnd = new WindowInteropHelper(this).Handle;
        WindowHelper.SetWindowPosTopMost(hwnd);
    }
}
