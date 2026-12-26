using NAudio.Wave;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TransparentTwitchChatWPF.Utils;
using Path = System.IO.Path;

namespace TransparentTwitchChatWPF.View.Settings;

/// <summary>
/// Interaction logic for ChatSettingsPage.xaml
/// </summary>
public partial class ChatSettingsPage : UserControl
{
    public event Action TwitchConnectionPageRequested;
    public event Action AppearancePageRequested;
    public event Action RestoreNativeChatDefaultsRequested;

    public ChatSettingsPage()
    {
        InitializeComponent();
        multichatPanel.DataContext = App.MultichatStatus;

        tbPopoutCSS.SyntaxHighlighting = ICSharpCode.AvalonEdit.Highlighting.HighlightingManager.Instance.GetDefinition("CSS");
        tbCSS2.SyntaxHighlighting = ICSharpCode.AvalonEdit.Highlighting.HighlightingManager.Instance.GetDefinition("CSS");
    }

    public void SetupValues()
    {
        LoadSoundClips();
        var comboxBoxItem = comboChatSound.Items.OfType<ComboBoxItem>().
            FirstOrDefault(x => x.Content.ToString() == App.Settings.GeneralSettings.ChatNotificationSound);
        if (comboxBoxItem == null)
            this.comboChatSound.SelectedIndex = 0;
        else
            this.comboChatSound.SelectedIndex = this.comboChatSound.Items.IndexOf(comboxBoxItem);

        this.comboChatSound2.SelectedIndex = this.comboChatSound.SelectedIndex;

        var settings = App.Settings.GeneralSettings;
        cbMultichatTwitch.IsChecked = settings.MultichatTwitchEnabled;
        cbMultichatKick.IsChecked = settings.MultichatKickEnabled;
        tbMultichatTwitch.Text = settings.MultichatTwitchUsername;
        tbMultichatKick.Text = settings.MultichatKickUsername;
        cbMultichatFade.IsChecked = settings.FadeChat;
        tbMultichatFadeTime.Text = settings.FadeTime;
        this.tbUsername.Text = App.Settings.GeneralSettings.Username;
        this.tb_nativeChatUsername.Text = App.Settings.jChatSettings.Channel;
        this.tbUsername2.Text = App.Settings.GeneralSettings.Username;
        this.tbTwitchPopoutUsername.Text = App.Settings.GeneralSettings.Username;
        this.cbRedemptions.IsChecked = App.Settings.GeneralSettings.RedemptionsEnabled;
        this.cbRedemptions2.IsChecked = App.Settings.GeneralSettings.RedemptionsEnabled;
        this.btGetChannelID.IsEnabled = App.Settings.GeneralSettings.RedemptionsEnabled;
        this.btGetChannelID2.IsEnabled = App.Settings.GeneralSettings.RedemptionsEnabled;
        this.tbUsername2.IsEnabled = App.Settings.GeneralSettings.RedemptionsEnabled;
        this.cbFade.IsChecked = App.Settings.GeneralSettings.FadeChat;
        this.tbFadeTime.Text = App.Settings.GeneralSettings.FadeTime;
        this.tbFadeTime.IsEnabled = App.Settings.GeneralSettings.FadeChat;

        //this.cbBotActivity.IsChecked = App.Settings.GeneralSettings.ShowBotActivity;
        this.comboTheme.SelectedIndex = App.Settings.GeneralSettings.ThemeIndex;

        // Twitch Popout Chat settings
        LoadTwitchPopoutCssSettings();

        this.cbBetterTtv.IsChecked = App.Settings.GeneralSettings.BetterTtv;
        this.cbBetterTtv_7tv.IsChecked = App.Settings.GeneralSettings.BetterTtv_7tv;
        this.cbBetterTtv_AdvMenu.IsChecked = App.Settings.GeneralSettings.BetterTtv_AdvEmoteMenu;
        this.cbFfz.IsChecked = App.Settings.GeneralSettings.FrankerFaceZ;


        if (Enum.IsDefined(typeof(ChatTypes), App.Settings.GeneralSettings.ChatType))
        {
            var chatType = (ChatTypes)App.Settings.GeneralSettings.ChatType;

            if (chatType == ChatTypes.CustomURL)
            {
                this.kapChatGrid.Visibility = Visibility.Hidden;
                this.twitchPopoutChat.Visibility = Visibility.Hidden;
                this.customURLGrid.Visibility = Visibility.Visible;
                this.jChatGrid.Visibility = Visibility.Hidden;

                this.tbURL.Text = App.Settings.GeneralSettings.CustomURL;
                this.tbCSS2.Text = App.Settings.GeneralSettings.CustomCSS;
            }
            else if (chatType == ChatTypes.TwitchPopout)
            {
                this.kapChatGrid.Visibility = Visibility.Hidden;
                this.twitchPopoutChat.Visibility = Visibility.Visible;
                this.customURLGrid.Visibility = Visibility.Hidden;
                this.jChatGrid.Visibility = Visibility.Hidden;
            }
            else if (chatType == ChatTypes.KapChat)
            {
                this.kapChatGrid.Visibility = Visibility.Visible;
                this.twitchPopoutChat.Visibility = Visibility.Hidden;
                this.customURLGrid.Visibility = Visibility.Hidden;
                this.jChatGrid.Visibility = Visibility.Hidden;

                this.tbURL.Text = string.Empty;

                if (string.IsNullOrEmpty(App.Settings.GeneralSettings.CustomCSS))
                {
                    this.tbCSS.Text = CustomCSS_Defaults.NoneTheme_CustomCSS;
                }
                else
                {
                    this.tbCSS.Text = App.Settings.GeneralSettings.CustomCSS;
                }
            }
            else if (chatType == ChatTypes.KapChat)
            {
                this.kapChatGrid.Visibility = Visibility.Hidden;
                this.twitchPopoutChat.Visibility = Visibility.Hidden;
                this.customURLGrid.Visibility = Visibility.Hidden;
                this.jChatGrid.Visibility = Visibility.Visible;

                this.tbURL.Text = string.Empty;
            }
        }
    }

    public bool TrySaveMultichat()
    {
        var twitch = NormalizeChannel(tbMultichatTwitch.Text);
        var kick = NormalizeChannel(tbMultichatKick.Text);
        bool twitchEnabled = cbMultichatTwitch.IsChecked == true;
        bool kickEnabled = cbMultichatKick.IsChecked == true;
        if (twitchEnabled && !Regex.IsMatch(twitch, @"\A[a-z0-9_]{1,25}\z"))
        {
            multichatError.Text = "Enter the Twitch channel name, for example example_channel.";
            tbMultichatTwitch.Focus();
            return false;
        }
        if (kickEnabled && !Regex.IsMatch(kick, @"\A[a-z0-9_-]{1,64}\z"))
        {
            multichatError.Text = "Enter the Kick channel name, for example example-channel.";
            tbMultichatKick.Focus();
            return false;
        }

        bool fadeEnabled = cbMultichatFade.IsChecked == true;
        bool validFadeTime = int.TryParse(tbMultichatFadeTime.Text, out var seconds) && seconds is >= 1 and <= 86400;
        if (fadeEnabled && !validFadeTime)
        {
            multichatError.Text = "Enter a fade time between 1 and 86400 seconds.";
            tbMultichatFadeTime.Focus();
            return false;
        }
        multichatError.Text = "";
        var settings = App.Settings.GeneralSettings;
        settings.MultichatTwitchEnabled = twitchEnabled;
        settings.MultichatKickEnabled = kickEnabled;
        settings.MultichatTwitchUsername = twitch;
        settings.MultichatKickUsername = kick;
        settings.ChatNotificationSound = comboMultichatSound.SelectedValue as string ?? "None";
        settings.FadeChat = fadeEnabled;
        if (validFadeTime) settings.FadeTime = seconds.ToString();
        return true;
    }

    private static string NormalizeChannel(string value) => value.Trim().TrimStart('@').ToLowerInvariant();

    public void SaveValues()
    {
        //this.config.RedemptionsEnabled = false;

        if (Enum.IsDefined(typeof(ChatTypes), App.Settings.GeneralSettings.ChatType))
        {
            var chatType = (ChatTypes)App.Settings.GeneralSettings.ChatType;

            if (chatType == ChatTypes.CustomURL)
            {
                App.Settings.GeneralSettings.CustomURL = this.tbURL.Text;

                if (!string.IsNullOrWhiteSpace(this.tbCSS2.Text) && !string.IsNullOrEmpty(this.tbCSS2.Text)
                    && (this.tbCSS2.Text.ToLower() != "css"))
                {
                    App.Settings.GeneralSettings.CustomCSS = this.tbCSS2.Text;
                }
                else
                    App.Settings.GeneralSettings.CustomCSS = string.Empty;
            }
            else if (chatType == ChatTypes.TwitchPopout)
            {
                if (string.IsNullOrEmpty(this.tbTwitchPopoutUsername.Text) || string.IsNullOrWhiteSpace(this.tbTwitchPopoutUsername.Text))
                {
                    this.tbTwitchPopoutUsername.Text = "username";
                }
                App.Settings.GeneralSettings.Username = this.tbTwitchPopoutUsername.Text;

                if (this.cbUseDefaultPopoutCSS.IsChecked ?? false)
                {
                    App.Settings.GeneralSettings.UseDefaultTwitchPopoutCSS = true;
                }
                else
                {
                    App.Settings.GeneralSettings.UseDefaultTwitchPopoutCSS = false;
                    App.Settings.GeneralSettings.TwitchPopoutCSS = this.tbPopoutCSS.Text;
                }

                App.Settings.GeneralSettings.BetterTtv = this.cbBetterTtv.IsChecked ?? false;
                App.Settings.GeneralSettings.BetterTtv_7tv = this.cbBetterTtv_7tv.IsChecked ?? false;
                App.Settings.GeneralSettings.BetterTtv_AdvEmoteMenu = this.cbBetterTtv_AdvMenu.IsChecked ?? false;
                App.Settings.GeneralSettings.FrankerFaceZ = this.cbFfz.IsChecked ?? false;
            }
            else if (chatType == ChatTypes.KapChat)
            {
                App.Settings.GeneralSettings.Username = this.tbUsername.Text;
                App.Settings.GeneralSettings.RedemptionsEnabled = this.cbRedemptions.IsChecked ?? false;
                App.Settings.GeneralSettings.FadeChat = this.cbFade.IsChecked ?? false;
                App.Settings.GeneralSettings.FadeTime = this.tbFadeTime.Text;
                //App.Settings.GeneralSettings.ShowBotActivity = this.cbBotActivity.IsChecked ?? false;
                App.Settings.GeneralSettings.ChatNotificationSound = this.comboChatSound.SelectedValue.ToString();
                App.Settings.GeneralSettings.ThemeIndex = this.comboTheme.SelectedIndex;

                if (App.Settings.GeneralSettings.ThemeIndex == 0)
                {
                    App.Settings.GeneralSettings.CustomCSS = this.tbCSS.Text;
                }
            }
            else if (chatType == ChatTypes.NativeChat)
            {
                App.Settings.GeneralSettings.Username = this.tb_nativeChatUsername.Text;
                App.Settings.jChatSettings.Channel = this.tb_nativeChatUsername.Text;
                App.Settings.GeneralSettings.jChatURL = string.Empty;
                App.Settings.GeneralSettings.RedemptionsEnabled = this.cbRedemptions2.IsChecked ?? false;
                if (App.Settings.GeneralSettings.RedemptionsEnabled)
                    App.Settings.GeneralSettings.Username = this.tbUsername2.Text;
                App.Settings.GeneralSettings.ChatNotificationSound = this.comboChatSound2.SelectedValue.ToString();
            }
        }
    }

    public void OnTwitchConnectionStatusChanged(TwitchConnectionStatus twitchConnectionStatus)
    {
        lblTwitchConnected.Foreground = Brushes.Blue;
        lblTwitchConnected2.Foreground = Brushes.Blue;

        Visibility getChannelButtonVisibility = Visibility.Hidden;

        if (twitchConnectionStatus.StatusState == TwitchConnectionStatusState.NotConnected)
        {
            getChannelButtonVisibility = Visibility.Visible;

            lblTwitchConnected.Foreground = Brushes.Gray;
            lblTwitchConnected2.Foreground = Brushes.Gray;
        }
        else if (twitchConnectionStatus.StatusState == TwitchConnectionStatusState.Active)
        {
            lblTwitchConnected.Foreground = Brushes.Green;
            lblTwitchConnected2.Foreground = Brushes.Green;
        }
        else if (twitchConnectionStatus.StatusState == TwitchConnectionStatusState.Inactive)
        {
            lblTwitchConnected.Foreground = Brushes.Gray;
            lblTwitchConnected2.Foreground = Brushes.Gray;
        }
        else if (twitchConnectionStatus.StatusState == TwitchConnectionStatusState.Error)
        {
            getChannelButtonVisibility = Visibility.Visible;

            lblTwitchConnected.Foreground = Brushes.Red;
            lblTwitchConnected2.Foreground = Brushes.Red;
        }

        btGetChannelID.Visibility = getChannelButtonVisibility;
        btGetChannelID2.Visibility = getChannelButtonVisibility;

        lblTwitchConnected.Content = twitchConnectionStatus.Message;
        lblTwitchConnected2.Content = twitchConnectionStatus.Message;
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

    public void LoadSoundClips()
    {
        var currentSound = comboMultichatSound.SelectedValue as string ?? App.Settings.GeneralSettings.ChatNotificationSound;
        comboMultichatSound.Items.Clear();
        comboMultichatSound.Items.Add(new ComboBoxItem { Content = "None", Tag = "None" });
        comboMultichatSound.SelectedIndex = 0;
        comboChatSound.Items.Clear();
        comboChatSound2.Items.Clear();

        comboChatSound.Items.Add(new ComboBoxItem() { Content = "None" });
        comboChatSound2.Items.Add(new ComboBoxItem() { Content = "None" });

        comboChatSound.SelectedIndex = 0;
        comboChatSound2.SelectedIndex = 0;

        string path = GetSoundClipsFolder();

        if (!Directory.Exists(path)) return;

        string[] filesWav = Directory.GetFiles(path, "*.wav");
        string[] filesMp3 = Directory.GetFiles(path, "*.mp3");

        foreach (string file in filesWav.Concat(filesMp3))
        {
            string fileName = Path.GetFileName(file);
            comboChatSound.Items.Add(new ComboBoxItem() { Content = fileName });
            comboChatSound2.Items.Add(new ComboBoxItem() { Content = fileName });
            comboMultichatSound.Items.Add(new ComboBoxItem { Content = Path.GetFileNameWithoutExtension(file), Tag = fileName });
        }

        if (comboMultichatSound.Items.OfType<ComboBoxItem>().Any(item => Equals(item.Tag, currentSound)))
            comboMultichatSound.SelectedValue = currentSound;
    }

    private void comboMultichatSound_DropDownClosed(object sender, EventArgs e)
    {
        if (comboMultichatSound.SelectedValue is string sound && sound != "None")
            PlayAudioFile(Path.Combine(GetSoundClipsFolder(), sound));
    }

    private void PlayAudioFile(string file)
    {
        if (File.Exists(file))
        {
            var audioFileReader = new AudioFileReader(file);
            {
                audioFileReader.Volume = App.Settings.GeneralSettings.OutputVolume;
                var waveOutDevice = new WaveOutEvent();
                {
                    waveOutDevice.Init(audioFileReader);
                    waveOutDevice.PlaybackStopped += (s, e) =>
                    {
                        audioFileReader.Dispose();
                        waveOutDevice.Dispose();
                    };
                    waveOutDevice.Play();
                }
            }
        }
    }

    public void ChatTypeChanged(ChatTypes chatType)
    {
        App.Settings.GeneralSettings.ChatType = (int)chatType;
        multichatPanel.Visibility = chatType == ChatTypes.Multichat ? Visibility.Visible : Visibility.Collapsed;

        switch (chatType)
        {
            case ChatTypes.NativeChat:
                this.kapChatGrid.Visibility = Visibility.Hidden;
                this.customURLGrid.Visibility = Visibility.Hidden;
                this.twitchPopoutChat.Visibility = Visibility.Hidden;
                this.jChatGrid.Visibility = Visibility.Visible;
                break;
            case ChatTypes.TwitchPopout:
                this.kapChatGrid.Visibility = Visibility.Hidden;
                this.customURLGrid.Visibility = Visibility.Hidden;
                this.twitchPopoutChat.Visibility = Visibility.Visible;
                this.jChatGrid.Visibility = Visibility.Hidden;

                LoadTwitchPopoutCssSettings();
                break;
            case ChatTypes.KapChat:
                this.kapChatGrid.Visibility = Visibility.Visible;
                this.customURLGrid.Visibility = Visibility.Hidden;
                this.twitchPopoutChat.Visibility = Visibility.Hidden;
                this.jChatGrid.Visibility = Visibility.Hidden;
                break;
            case ChatTypes.CustomURL:
                this.kapChatGrid.Visibility = Visibility.Hidden;
                this.customURLGrid.Visibility = Visibility.Visible;
                this.twitchPopoutChat.Visibility = Visibility.Hidden;
                this.jChatGrid.Visibility = Visibility.Hidden;
                break;
            default:
                this.kapChatGrid.Visibility = Visibility.Hidden;
                this.customURLGrid.Visibility = Visibility.Hidden;
                this.twitchPopoutChat.Visibility = Visibility.Hidden;
                this.jChatGrid.Visibility = Visibility.Hidden;
                break;
        }
    }

    // --- Event Handlers --------------------------------------------------------------------------------

    private void cbRedemptions_Unchecked(object sender, RoutedEventArgs e)
    {
        bool isActive = false;

        if (!string.IsNullOrEmpty(App.Settings.GeneralSettings.ChannelID) &&
            !string.IsNullOrEmpty(App.Settings.GeneralSettings.OAuthToken))
        {
            isActive = true;
        }

        string status = "Connected (Inactive)";
        if (!isActive) status = "Not Connected";

        this.lblTwitchConnected.Content = status;
        this.lblTwitchConnected.Foreground = Brushes.Gray;
        this.btGetChannelID.Visibility = Visibility.Hidden;

        this.lblTwitchConnected2.Content = status;
        this.lblTwitchConnected2.Foreground = Brushes.Gray;
        this.btGetChannelID2.Visibility = Visibility.Hidden;
    }

    private void comboChatSound_DropDownClosed(object sender, EventArgs e)
    {
        string file = Path.Combine(GetSoundClipsFolder(), this.comboChatSound.SelectedValue.ToString());

        PlayAudioFile(file);
    }

    private void comboChatSound_DropDownClosed2(object sender, EventArgs e)
    {
        string file = Path.Combine(GetSoundClipsFolder(), this.comboChatSound2.SelectedValue.ToString());

        PlayAudioFile(file);
    }

    private void cbRedemptions_Checked(object sender, RoutedEventArgs e)
    {
        bool isActive = false;

        if (!string.IsNullOrEmpty(App.Settings.GeneralSettings.ChannelID) &&
            !string.IsNullOrEmpty(App.Settings.GeneralSettings.OAuthToken))
        {
            isActive = true;
        }

        string status = "Connected (Active)";
        if (!isActive) status = "Not Connected";

        this.lblTwitchConnected.Content = status;
        this.lblTwitchConnected.Foreground = isActive ? Brushes.Green : Brushes.Gray;
        this.btGetChannelID.Visibility = isActive ? Visibility.Hidden : Visibility.Visible;
        this.btGetChannelID.IsEnabled = !isActive;

        this.lblTwitchConnected2.Content = status;
        this.lblTwitchConnected2.Foreground = isActive ? Brushes.Green : Brushes.Gray;
        this.btGetChannelID2.Visibility = isActive ? Visibility.Hidden : Visibility.Visible;
        this.btGetChannelID2.IsEnabled = !isActive;

        App.Settings.GeneralSettings.RedemptionsEnabled = cbRedemptions.IsChecked ?? false;
    }

    private void comboTheme_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (comboTheme.SelectedIndex == 0)
        {
            tbCSS.Visibility = Visibility.Visible;
            lblCSS.Visibility = Visibility.Visible;
        }
        else
        {
            tbCSS.Visibility = Visibility.Hidden;
            lblCSS.Visibility = Visibility.Hidden;
        }
    }

    private void cbFade_Checked(object sender, RoutedEventArgs e)
    {
        this.tbFadeTime.IsEnabled = true;
    }

    private void cbFade_Unchecked(object sender, RoutedEventArgs e)
    {
        this.tbFadeTime.IsEnabled = false;
    }

    private void btGetChannelID_Click(object sender, RoutedEventArgs e)
    {
        TwitchConnectionPageRequested?.Invoke();
    }

    private void btOpenChatFilterSettings_Click(object sender, RoutedEventArgs e)
    {
        ChatFilters chatFiltersWindow = new ChatFilters();
        chatFiltersWindow.ShowDialog();
    }

    private void Hyperlink_RequestNavigate(object sender, System.Windows.Navigation.RequestNavigateEventArgs e)
    {
        ShellHelper.OpenUrl(e.Uri.AbsoluteUri);
        e.Handled = true;
    }

    private void btRestoreNativeChatDefaults_Click(object sender, RoutedEventArgs e)
    {
        var result = MessageBox.Show(
            "This will overwrite all NativeChat overlay files with the built-in defaults.\n\n" +
            "Any direct edits you made to those files on disk will be lost.\n\nContinue?",
            "Restore NativeChat Defaults",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (result == MessageBoxResult.Yes)
            RestoreNativeChatDefaultsRequested?.Invoke();
    }

    private void HyperlinkButtonAppearanceSettings_Click(object sender, RoutedEventArgs e)
    {
        AppearancePageRequested?.Invoke();
    }
    
    private void cbUseDefaultPopoutCSS_Checked(object sender, RoutedEventArgs e)
    {
        tbPopoutCSS.Text = CustomCSS_Defaults.TwitchPopoutChat;
        tbPopoutCSS.IsReadOnly = true;
    }

    private void cbUseDefaultPopoutCSS_Unchecked(object sender, RoutedEventArgs e)
    {
        tbPopoutCSS.Text = string.IsNullOrEmpty(App.Settings.GeneralSettings.TwitchPopoutCSS)
            ? CustomCSS_Defaults.TwitchPopoutChat
            : App.Settings.GeneralSettings.TwitchPopoutCSS;
        tbPopoutCSS.IsReadOnly = false;
    }

    private void LoadTwitchPopoutCssSettings()
    {
        bool useDefaultCss = App.Settings.GeneralSettings.UseDefaultTwitchPopoutCSS;
        cbUseDefaultPopoutCSS.IsChecked = useDefaultCss;
        tbPopoutCSS.Text = useDefaultCss || string.IsNullOrEmpty(App.Settings.GeneralSettings.TwitchPopoutCSS)
            ? CustomCSS_Defaults.TwitchPopoutChat
            : App.Settings.GeneralSettings.TwitchPopoutCSS;
        tbPopoutCSS.IsReadOnly = useDefaultCss;
    }
}
