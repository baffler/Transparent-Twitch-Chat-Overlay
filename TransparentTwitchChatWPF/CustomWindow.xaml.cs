using Jot;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using System.Diagnostics;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using TransparentTwitchChatWPF.Utils;
using TransparentTwitchChatWPF.View.Settings;
using Application = System.Windows.Application;
using Brushes = System.Windows.Media.Brushes;
using MessageBox = System.Windows.MessageBox;
using Point = System.Windows.Point;

namespace TransparentTwitchChatWPF
{
    /// <summary>
    /// Interaction logic for CustomWindow.xaml
    /// </summary>
    public partial class CustomWindow : Window, BrowserWindow
    {

        private readonly MainWindow _mainWindow;
        private readonly Thickness _noBorderThickness = new Thickness(0);
        private readonly Thickness _borderThickness = new Thickness(4);
        private readonly Color _borderColor = (Color)ColorConverter.ConvertFromString("#5D077F");

        private WindowDisplayMode _currentMode;
        private bool _isOverlayInteractable = false;
        //private readonly string _customUrl = "";
        //private readonly string _hashCode = "";

        Thickness noBorderThickness = new Thickness(0);
        Thickness borderThickness = new Thickness(4);

        private Button _closeButton;
        private WebView2 webView;
        private bool hasWebView2Runtime = false;
        private bool webViewProcessFailed = false;
        private readonly BrowserFailures _browserFailures = new();
        private bool _webViewReady = false;
        private bool _isClosed = false;

        // Tracked properties
        public string Url { get; set; }
        public string HashCode { get; set; }
        public string DisplayName { get; set; }
        public double ZoomLevel { get; set; }
        public byte OpacityLevel { get; set; }
        public string customCSS { get; set; }
        public string customJS { get; set; }
        public bool AllowInteraction { get; set; }

        public CustomWindow(MainWindow main, string URL, string displayName, string CustomCSS, bool allowInteraction)
        {
            this._mainWindow = main;

            Url = URL;
            ZoomLevel = 1;
            OpacityLevel = 0;
            customCSS = CustomCSS;
            customJS = "";
            AllowInteraction = allowInteraction;

            InitializeComponent();

            HashCode = Hasher.Create64BitHash(URL);
            
            if (string.IsNullOrEmpty(displayName))
                DisplayName = HashCode;
            else
                DisplayName = displayName;

            App.Settings.Tracker.Configure<CustomWindow>()
                .Id(w => w.HashCode, null, false)
                .Properties(cw => new
                {
                    cw.Url,
                    cw.HashCode,
                    cw.DisplayName,
                    cw.ZoomLevel,
                    cw.OpacityLevel,
                    cw.customCSS,
                    cw.customJS,
                    cw.AllowInteraction,
                    cw.Top, cw.Width, cw.Height, cw.Left, cw.WindowState
                })
                .PersistOn(nameof(Window.Closing))
                // Not on Closing: the user can still cancel that, and then later changes have to be saved too
                .StopTrackingOn(nameof(Window.Closed));
            App.Settings.Tracker.Track(this);

            this.Title = DisplayName;

            // TODO: Setting this here to make sure we use the URL passed in the constructor
            // otherwise it could load a value that is invalid possibly?
            Url = URL;

            if (ZoomLevel <= 0) ZoomLevel = 1;

            menuItemCheckboxAllowInteraction.IsChecked = AllowInteraction;

            InitializeWebViewAsync();
        }

        public void Persist()
        {
            App.Settings.Tracker.Persist(this);
        }

        /// <summary>
        /// Changes what this widget shows and saves it. Everything else, like its size, position, zoom and opacity,
        /// stays the same. With a new address the widget is saved under a new id, and the caller
        /// has to delete what was saved under the old one.
        /// </summary>
        public void Edit(string url, string displayName, string css, bool allowInteraction)
        {
            bool urlChanged = url != Url;
            bool cssChanged = css != (customCSS ?? "");
            bool samePage = url.Split('#')[0] == Url.Split('#')[0];

            Url = url;
            HashCode = Hasher.Create64BitHash(url);
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? HashCode : displayName.Trim();
            customCSS = css;
            menuItemCheckboxAllowInteraction.IsChecked = allowInteraction; // Its event handlers apply the change

            UpdateTitle();
            Persist();

            // A browser that is still starting loads the page with the new values by itself
            if (!_webViewReady) return;

            if (urlChanged && samePage)
            {
                // Only the part after # is different. Navigating there doesn't load the page again,
                // so it would go on with what it read from the old address.
                string newUrl = JsonSerializer.Serialize(url);
                webView.ExecuteScriptAsync(
                    $"{{ const url = new URL({newUrl}).href; location.replace(url); if (location.href === url) location.reload(); }}");
            }
            else if (urlChanged)
            {
                SetBackgroundOpacity(OpacityLevel); // It's solid if reloading the old address failed
                NavigateToUrl(url);
            }
            else if (cssChanged)
            {
                webView.Reload();
            }
        }

        #region Setup And Initialization
        private async void InitializeWebViewAsync()
        {
            try
            {
                string version = CoreWebView2Environment.GetAvailableBrowserVersionString();
                if (string.IsNullOrEmpty(version))
                {
                    hasWebView2Runtime = false;
                    PlaceholderOverlay.Visibility = Visibility.Visible;
                    return;
                }
            }
            catch (Exception)
            {
                hasWebView2Runtime = false;
                PlaceholderOverlay.Visibility = Visibility.Visible;
                return;
            }

            hasWebView2Runtime = true;

            // Make sure the placeholder overlay is hidden
            PlaceholderOverlay.Visibility = Visibility.Collapsed;

            await SetupWebViewAsync();
        }

        private async Task SetupWebViewAsync(bool isReplacement = false)
        {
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

            if (_isClosed)
            {
                webView.Dispose();
                return;
            }
            _webViewReady = true;

            //webView.CoreWebView2InitializationCompleted += webView_CoreWebView2InitializationCompleted;
            webView.NavigationCompleted += webView_NavigationCompleted;
            WebView2 browser = webView;
            browser.CoreWebView2.ProcessFailed += (_, e) => OnBrowserProcessFailed(browser, e);

            webView.CoreWebView2.Profile.PreferredColorScheme = CoreWebView2PreferredColorScheme.Auto;

            // Finalize setup.
            //this.jsCallbackFunctions = new JsCallbackFunctions();
            //webView.CoreWebView2.AddHostObjectToScript("jsCallbackFunctions", this.jsCallbackFunctions);

            SetupBrowser();

            // This ensures the display mode is set only after the browser is fully initialized.
            // A replacement must not bring back borders that the user has hidden.
            SetDisplayMode(isReplacement ? _currentMode : WindowDisplayMode.Setup);
        }

        private void SetupBrowser()
        {
            webView.DefaultBackgroundColor = System.Drawing.Color.Transparent;
            SetBackgroundOpacity(OpacityLevel);
            //SetInteractable(AllowInteraction);

            if (!string.IsNullOrWhiteSpace(this.Url))
            {
                NavigateToUrl(this.Url);
            }
        }
        #endregion

        #region Window/UI State Management
        public async Task RefreshState()
        {
            // Immediately apply native UI changes
            SetDisplayMode(_currentMode);

            // Then, apply the web content changes
            await ApplyWebPageStyles();
        }

        public void SetDisplayMode(WindowDisplayMode mode)
        {
            _currentMode = mode;
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero) return; // Exit if window isn't ready

            switch (mode)
            {
                case WindowDisplayMode.Setup:
                    // STATE: Borders are visible for configuration.
                    WindowHelper.SetWindowInteractable(hwnd); // Make frame interactable
                    if (webView != null)
                    {
                        this.Dispatcher.Invoke(() =>
                        {
                            webView.IsHitTestVisible = AllowInteraction;
                            webView.Focusable = AllowInteraction;
                        });
                    }

                    this.WindowStyle = WindowStyle.None;
                    this.BorderThickness = this.borderThickness;

                    this.AppTitleBar.Visibility = Visibility.Visible;
                    this.FooterBar.Visibility = Visibility.Visible;
                    this.ResizeMode = ResizeMode.CanResizeWithGrip;
                    this.webView.SetValue(Grid.RowSpanProperty, 1);
                    this.ShowInTaskbar = true;

                    SetCloseButtonVisibility(true);
                    UpdateTitle();
                    SetBackgroundOpacity(OpacityLevel);

                    break;

                case WindowDisplayMode.Overlay:
                    // STATE: Borders are hidden for overlay/in-game use.
                    WindowHelper.SetWindowClickThrough(hwnd); // Make EVERYTHING click-through
                    _isOverlayInteractable = false; // Always reset toggle when entering overlay mode
                    if (webView != null)
                    {
                        this.Dispatcher.Invoke(() =>
                        {
                            webView.IsHitTestVisible = AllowInteraction;
                            webView.Focusable = AllowInteraction;
                        });
                    }

                    this.WindowStyle = WindowStyle.None;
                    this.Background = Brushes.Transparent;
                    this.BorderThickness = this.noBorderThickness;

                    this.AppTitleBar.Visibility = Visibility.Collapsed;
                    this.FooterBar.Visibility = Visibility.Collapsed;
                    this.ResizeMode = ResizeMode.NoResize;
                    this.webView.SetValue(Grid.RowSpanProperty, 2);
                    this.ShowInTaskbar = false;
                    
                    SetCloseButtonVisibility(false);
                    UpdateTitle();
                    SetBackgroundOpacity(OpacityLevel);

                    break;
            }
        }

        private void btnHide_Click(object sender, RoutedEventArgs e)
        {
            hideBorders();
        }

        public void ToggleBorderVisibility()
        {
            if (_currentMode == WindowDisplayMode.Overlay)
            {
                SetDisplayMode(WindowDisplayMode.Setup);
            }
            else
            {
                SetDisplayMode(WindowDisplayMode.Overlay);
            }
        }

        public async void drawBorders()
        {
            SetDisplayMode(WindowDisplayMode.Setup);
            await ApplyWebPageStyles();
        }

        public async void hideBorders()
        {
            SetDisplayMode(WindowDisplayMode.Overlay);
            await ApplyWebPageStyles();
        }

        public void SetInteractable(bool interactable)
        {
            // --- Guard Clauses: Do nothing if conditions aren't met ---
            if (!AllowInteraction) return; // Rule 1: setting must allow interaction.
            if (_currentMode != WindowDisplayMode.Overlay) return; // Rule 2: Only works in Overlay mode.

            // Toggle the state
            _isOverlayInteractable = interactable;

            // Apply the change
            if (webView != null)
            {
                this.Dispatcher.Invoke(() =>
                {
                    webView.IsHitTestVisible = _isOverlayInteractable;
                    webView.Focusable = _isOverlayInteractable;
                });
            }

            var hwnd = new WindowInteropHelper(this).Handle;
            if (_isOverlayInteractable)
            {
                WindowHelper.SetWindowInteractable(hwnd);
                this.AppTitleBar.Visibility = Visibility.Visible;
                UpdateTitle();
                SetBackgroundOpacity(OpacityLevel);
            }
            else
            {
                WindowHelper.SetWindowClickThrough(hwnd);
                this.AppTitleBar.Visibility = Visibility.Collapsed;
                UpdateTitle();
                SetBackgroundOpacity(OpacityLevel);
            }
        }

        public void ResetWindowState()
        {
            drawBorders();
            this.WindowState = WindowState.Normal;
            this.Left = 10;
            this.Top = 10;
            this.Height = 450;
            this.Width = 300;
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


        private void SetBackgroundOpacity(byte opacity)
        {
            // Convert the 0-255 byte to a 0.0-1.0 double.
            double remappedOpacity = opacity / 255.0;

            // If interactable, ensure the minimum opacity is 0.01.
            // Otherwise, the value is already valid.
            bool isInteractable = (AllowInteraction && _isOverlayInteractable) ||
                                  (AllowInteraction && _currentMode == WindowDisplayMode.Setup);

            double finalOpacity = isInteractable
                ? Math.Max(0.01, remappedOpacity)
                : remappedOpacity;

            Debug.WriteLine($"Setting background opacity to: {finalOpacity}");

            this.overlay.Opacity = finalOpacity;
            this.FooterBar.Opacity = finalOpacity;
        }
        #endregion

        #region Browser Events
        private async void webView_NavigationCompleted(object sender, Microsoft.Web.WebView2.Core.CoreWebView2NavigationCompletedEventArgs e)
        {
            this.webView.Dispatcher.Invoke(new Action(() => { SetZoomFactor(ZoomLevel); }));

            // Insert some custom CSS for webcaptioner.com domain
            if (this.Url.ToLower().Contains("webcaptioner.com"))
            {
                await this.webView.ExecuteScriptAsync(InsertCustomCSS(CustomCSS_Defaults.WebCaptioner));
            }

            if (!string.IsNullOrEmpty(this.customCSS))
            {
                await this.webView.ExecuteScriptAsync(InsertCustomCSS(this.customCSS));
            }

            // Apply the initial overflow style after the page has loaded
            await ApplyWebPageStyles();
        }

        private void OnBrowserProcessFailed(WebView2 browser, CoreWebView2ProcessFailedEventArgs e)
        {
            if (browser != webView || _isClosed) return; // Already replaced, or not needed anymore

            BrowserFix fix = _browserFailures.GetFix(e.ProcessFailedKind, DateTime.UtcNow);
            Debug.WriteLine($"A widget's WebView2 process failed: {e.ProcessFailedKind}, reason: {e.Reason}, fix: {fix}");
            if (fix == BrowserFix.None) return;

            string problem = $"'{e.ProcessFailedKind}' Reason: '{e.Reason}'";

            // Done a bit later, because the browser can't be removed while it's still reporting this.
            Dispatcher.BeginInvoke(() => ReplaceBrowserAsync(browser, fix == BrowserFix.ReplaceAfterAsking ? problem : null));
        }

        /// <summary>
        /// Loads the widget again in a new browser. If there's a problem to show, it waits until the user has seen it.
        /// </summary>
        private async Task ReplaceBrowserAsync(WebView2 failedBrowser, string problem)
        {
            if (problem != null)
                MessageBox.Show(this, $"The widget \"{DisplayName}\" keeps crashing. Click OK to load it again.\n{problem}", "WebView2 Error", MessageBoxButton.OK, MessageBoxImage.Error);

            // Another failure can have replaced it already
            if (failedBrowser != webView || _isClosed || App.IsShuttingDown) return;

            _webViewReady = false;
            this.mainWindowGrid.Children.Remove(webView);
            webView.Dispose();

            try
            {
                await SetupWebViewAsync(isReplacement: true);
            }
            catch (Exception ex)
            {
                // Its settings are kept, so it's back the next time the app starts
                Debug.WriteLine($"Failed to start a widget's browser again: {ex.Message}");
                webViewProcessFailed = true;
                if (!_isClosed) this.Close();
            }
        }
        #endregion

        #region Browser Methods
        private async Task ApplyWebPageStyles()
        {
            // Check if we are in Overlay mode and apply the correct overflow style
            bool shouldHideOverflow = (_currentMode == WindowDisplayMode.Overlay);

            // In your code, you had a method called SetBodyOverflow - we'll assume it's InjectOverflowStyle now
            await InjectOverflowStyle(shouldHideOverflow);
        }

        private async Task InjectOverflowStyle(bool inject)
        {
            // Ensure the webView is ready
            if (webView == null || webView.CoreWebView2 == null)
            {
                return;
            }

            try
            {
                string script;
                if (inject)
                {
                    // Use !important to override the site's CSS. Apply to both html and body.
                    script = @"
                        document.documentElement.style.setProperty('overflow', 'hidden', 'important');
                        document.body.style.setProperty('overflow', 'hidden', 'important');
                    ";
                }
                else
                {
                    // Cleanly remove our override and let the page's own CSS take back control.
                    script = @"
                        document.documentElement.style.removeProperty('overflow');
                        document.body.style.removeProperty('overflow');
                    ";
                }

                // Execute the script to directly set the style on the body element
                await webView.CoreWebView2.ExecuteScriptAsync(script);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Failed to set body overflow: {ex.Message}");
            }
        }

        private void NavigateToUrl(string url)
        {
            try
            {
                this.webView.CoreWebView2.Navigate(url);
            }
            catch (Exception ex)
            {
                string urlStatus = string.IsNullOrEmpty(url) ? "<Empty>" : url;
                Debug.WriteLine($"Failed to navigate to a widget's URL: {ex.Message}\n{ex.StackTrace}");
                MessageBox.Show($"Failed to navigate to the custom chat URL. Please check the URL and try again.\n\nUrl: '{urlStatus}'", "Error", MessageBoxButton.OK, MessageBoxImage.Error);

                try
                {
                    webView.CoreWebView2.NavigateToString($"""
                        <html>
                            <head><title>Error</title></head>
                            <body style='color: #D3D3D3; background-color: #2B2B2B; font-family: sans-serif; text-align: center; padding-top: 50px;'>
                                <h1>Something went wrong</h1>
                                <p>Could not load the requested page @: '{url}'</p>
                            </body>
                        </html>
                    """);
                    SetBackgroundOpacity(255);
                }
                catch (Exception fallbackEx)
                {
                    Debug.WriteLine($"Failed to navigate to the fallback error page: {fallbackEx.Message}");
                }
            }
        }

        private string InsertCustomCSS(string CSS)
        {
            string uriEncodedCSS = Uri.EscapeDataString(CSS);
            string script = "const ttcCSS = document.createElement('style');";
            script += "ttcCSS.innerHTML = decodeURIComponent(\"" + uriEncodedCSS + "\");";
            script += "document.querySelector('head').appendChild(ttcCSS);";
            return script;
        }

        private void SetZoomFactor(double zoom)
        {
            if (zoom <= 0.1) zoom = 0.1;
            if (zoom > 4) zoom = 4;

            this.webView.ZoomFactor = zoom;
            ZoomLevel = zoom;
        }
        #endregion

        #region Menu Items
        private void MenuItem_CopyUrl(object sender, RoutedEventArgs e)
        {
            Clipboard.SetText(this.Url);
        }

        private void MenuItem_SetDisplayName(object sender, RoutedEventArgs e)
        {
            var inputWindow = new InputWindow("Window Display Name");
            inputWindow.Owner = this; // Set the owner to center the dialog over the main window

            // ShowDialog() returns a nullable boolean
            if (inputWindow.ShowDialog() == true)
            {
                string name = inputWindow.ResponseText.Trim();
                if (string.IsNullOrEmpty(name))
                {
                    MessageBox.Show("Display name cannot be empty.", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                DisplayName = name;
                UpdateTitle();
                _mainWindow.OnWidgetsChanged();
            }
        }

        private async void MenuItemInteraction_Checked(object sender, RoutedEventArgs e)
        {
            AllowInteraction = true;
            await RefreshState();
        }

        private async void MenuItemInteraction_Unchecked(object sender, RoutedEventArgs e)
        {
            AllowInteraction = false;
            await RefreshState();
        }

        private void btnSettings_Click(object sender, RoutedEventArgs e)
        {
            //WindowSettings cfg = new WindowSettings { isCustomURL = true, URL = this.customURL };
            //ShowSettingsWindow(cfg);

            Point screenPos = btnSettings.PointToScreen(new Point(0, btnSettings.ActualHeight));
            settingsBtnContextMenu.IsOpen = false;
            //settingsBtnContextMenu.PlacementTarget = this.btnSettings;
            settingsBtnContextMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.Absolute;
            settingsBtnContextMenu.HorizontalOffset = screenPos.X;
            settingsBtnContextMenu.VerticalOffset = screenPos.Y;
            settingsBtnContextMenu.IsOpen = true;
        }
        private void MenuItem_IncOpacity(object sender, RoutedEventArgs e)
        {
            OpacityLevel = (byte)Math.Clamp(OpacityLevel + 15, 0, 255);
            SetBackgroundOpacity(OpacityLevel);
        }

        private void MenuItem_DecOpacity(object sender, RoutedEventArgs e)
        {
            OpacityLevel = (byte)Math.Clamp(OpacityLevel - 15, 0, 255);
            SetBackgroundOpacity(OpacityLevel);
        }

        private void MenuItem_ResetOpacity(object sender, RoutedEventArgs e)
        {
            OpacityLevel = 0;
            SetBackgroundOpacity(OpacityLevel);
        }

        private void MenuItem_VisitWebsite(object sender, RoutedEventArgs e)
        {
            ShellHelper.OpenUrl("https://github.com/baffler/Transparent-Twitch-Chat-Overlay/releases");
            e.Handled = true;
        }

        private void MenuItem_ZoomIn(object sender, RoutedEventArgs e)
        {
            if (ZoomLevel < 4.0)
            {
                SetZoomFactor(ZoomLevel + 0.1);
                ZoomLevel = this.webView.ZoomFactor;
            }
        }

        private void MenuItem_ZoomOut(object sender, RoutedEventArgs e)
        {
            if (ZoomLevel > 0.1)
            {
                SetZoomFactor(ZoomLevel - 0.1);
                ZoomLevel = this.webView.ZoomFactor;
            }
        }

        private void MenuItem_ZoomReset(object sender, RoutedEventArgs e)
        {
            SetZoomFactor(1);
            ZoomLevel = 1;
        }

        private void MenuItem_DevToolsClick(object sender, RoutedEventArgs e)
        {
            this.webView.CoreWebView2.OpenDevToolsWindow();
        }

        private void MenuItem_ReloadClick(object sender, RoutedEventArgs e)
        {
            NavigateToUrl(this.Url);
        }

        private void MenuItem_EditCSSClick(object sender, RoutedEventArgs e)
        {
            TextEditorWindow textEditorWindow = new TextEditorWindow(TextEditorType.CSS, this.customCSS);
            textEditorWindow.TextEdited += TextEditorWindow_TextEdited;
            this.Closed += (s, args) => textEditorWindow.Close(); // Saving in it would bring back a removed widget's file
            textEditorWindow.Show();
        }

        private void TextEditorWindow_TextEdited(object sender, TextEditedEventArgs e)
        {
            this.customCSS = e.EditedText;
            this.Persist(); // Save the changes
            this.webView.Reload();
        }

        private void MenuItemExitApp_Click(object sender, RoutedEventArgs e)
        {
            App.IsShuttingDown = true;
            Application.Current.Shutdown();
        }
        #endregion

        #region Window Events
        private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (App.IsShuttingDown || webViewProcessFailed)
            {
                e.Cancel = false; // Allow the window to close normally
                return;
            }

            if (ConfirmRemove(new WidgetInfo(this.Url, this.DisplayName)))
            {
                // Closing saves this window once more, so its settings can only be deleted after that
                this.Closed += (s, args) => this._mainWindow.RemoveCustomWindow(this.Url);
                e.Cancel = false;
            }
            else
            {
                e.Cancel = true;
            }
        }

        protected override void OnClosed(EventArgs e)
        {
            base.OnClosed(e);
            _isClosed = true;

            // Without this the page keeps running after its window is gone, and a removed alert would still play its sounds.
            // Done a bit later, because the browser itself can be what's closing the window.
            if (_webViewReady && !App.IsShuttingDown)
                Dispatcher.BeginInvoke(() => webView.Dispose());
        }

        public static bool ConfirmRemove(WidgetInfo widget)
        {
            return MessageBox.Show($"Remove \"{widget.Name}\" ({widget.Site})?\n\nThis closes the widget and deletes its settings.",
                "Remove Widget", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes;
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                var thisWindow = sender as Window;

                if (thisWindow != null)
                {
                    var titleBarControl = thisWindow.FindChildByType<DependencyObject>("ModernWpf.Controls.Primitives.TitleBarControl");
                    if (titleBarControl != null)
                    {
                        _closeButton = titleBarControl.FindChild<Button>("CloseButton");
                    }
                }
            }
            catch {}
        }
        #endregion

        public void SetTopMost(bool topMost)
        {
            if (this.WindowState == WindowState.Minimized)
            {
                this.WindowState = WindowState.Normal;
            }

            var hwnd = new WindowInteropHelper(this).Handle;
            WindowHelper.SetWindowPosTopMost(hwnd);
        }

        #region Helpers
        private void UpdateTitle()
        {
            var isInteractable = AllowInteraction && (_currentMode == WindowDisplayMode.Setup || _isOverlayInteractable);
            if (isInteractable)
            {
                this.Title = $"{DisplayName} [Interactable]";
                this.InteractableIcon.Visibility = Visibility.Visible;
            }
            else
            {
                this.Title = DisplayName;
                this.InteractableIcon.Visibility = Visibility.Collapsed;
            }
        }
        #endregion

    }
}
