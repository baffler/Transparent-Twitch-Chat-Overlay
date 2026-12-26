using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using Color = System.Windows.Media.Color;

namespace TransparentTwitchChatWPF.View.Settings;

public enum WhoToShow
{
    Everyone,
    HighlightMyList,
    OnlyMyList
}

/// <summary>
/// The settings window's working copy. It's filled when the window opens, every page edits it, and Save writes it back.
/// To cancel, drop it: the real settings aren't touched before Save.
///
/// Save only writes what the user changed. The app can change settings by itself while the window is open
/// (a Twitch login, the update prompt, a missing sound device), and those changes must not be undone.
///
/// To add a setting: add a property, read it in the constructor and write it in Save.
/// </summary>
public class SettingsDraft : INotifyPropertyChanged
{
    // The settings the Appearance page may change. It also sends the channel, bots, commands, blocked words and
    // blocked people, but those are edited in this window, so they're left out here.
    private static readonly string[] AppearanceKeys =
    {
        "size", "emoteScale", "scale", "font", "height", "weight", "stroke", "shadow",
        "animate", "fade", "readable", "hideBadges", "hidePaints", "showPronouns", "hideColon",
        "smallCaps", "invert", "bigSoloEmotes", "center", "sms", "messageImage",
        "disableSync", "disablePruning",
        "pronounColorMode", "pronounSingleColor1", "pronounSingleColor2", "pronounCustomColors"
    };

    private readonly AppSettings _settings;
    private readonly string _savedUsername;
    private readonly string _savedNativeChatChannel;
    private readonly bool _savedBlockBotActivity;
    private readonly bool _savedShowBots;

    // How the draft looked before the user touched it.
    private readonly SettingsDraft _loaded;
    private readonly string[] _loadedMyList;
    private readonly string[] _loadedBlockedPeople;

    private ChatTypes _chatType;
    private string _editedChannel;
    private string _customUrl;
    private bool? _editedHideBots;
    private int _kapChatTheme;
    private bool _fadeChat;
    private string _customCss;
    private bool _useDefaultPopoutCss;
    private string _popoutCss;
    private WhoToShow _whoToShow;
    private Hotkey _toggleBordersHotkey;
    private Hotkey _toggleInteractableHotkey;
    private Hotkey _bringToTopHotkey;
    private int _zoomPercent;
    private int _opacityPercent;
    private int _volumePercent;
    private string _soundFolder;
    private bool _checkForUpdates;
    private JsonObject _appearance;

    public event PropertyChangedEventHandler PropertyChanged;

    public SettingsDraft(AppSettings settings)
    {
        _settings = settings;
        GeneralSettings general = settings.GeneralSettings;
        jChatConfig nativeChat = settings.jChatSettings;

        // Chat
        _chatType = Enum.IsDefined(typeof(ChatTypes), general.ChatType) ? (ChatTypes)general.ChatType : ChatTypes.NativeChat;
        _savedUsername = general.Username ?? string.Empty;
        _savedNativeChatChannel = nativeChat.Channel ?? string.Empty;
        _customUrl = general.CustomURL ?? string.Empty;
        ShowRedemptions = general.RedemptionsEnabled;
        BetterTtv = general.BetterTtv;
        BetterTtvEmoteMenu = general.BetterTtv_AdvEmoteMenu;
        SevenTv = general.BetterTtv_7tv;
        FrankerFaceZ = general.FrankerFaceZ;

        // Appearance of the chat types that don't use the web page
        _kapChatTheme = general.ThemeIndex;
        _fadeChat = general.FadeChat;
        FadeSeconds = ParseFadeTime(general.FadeTime) ?? 120;
        _customCss = general.CustomCSS ?? string.Empty;
        _useDefaultPopoutCss = general.UseDefaultTwitchPopoutCSS;
        _popoutCss = general.TwitchPopoutCSS ?? string.Empty;

        // Filters
        _whoToShow = general.AllowedUsersOnlyChat ? WhoToShow.OnlyMyList
            : general.HighlightUsersChat ? WhoToShow.HighlightMyList
            : WhoToShow.Everyone;
        MyList = new ObservableCollection<string>((general.AllowedUsersList ?? new StringCollection()).Cast<string>());
        AllMods = general.FilterAllowAllMods;
        AllVips = general.FilterAllowAllVIPs;
        MyListColor = general.ChatHighlightColor;
        ModsColor = general.ChatHighlightModsColor;
        VipsColor = general.ChatHighlightVIPsColor;
        BlockedPeople = new ObservableCollection<string>(settings.GetBlockedPeople());
        _savedBlockBotActivity = general.BlockBotActivity;
        _savedShowBots = nativeChat.ShowBots;
        HideCommands = nativeChat.HideCommands;
        BlockedWords = nativeChat.Regex ?? string.Empty;

        // Overlay
        _zoomPercent = (int)Math.Round(general.ZoomLevel * 100);
        _opacityPercent = (int)Math.Round(general.OpacityLevel / 255.0 * 100);
        AllowInteraction = general.AllowInteraction;
        HideTaskbarIcon = general.HideTaskbarIcon;
        _toggleBordersHotkey = general.ToggleBordersHotkey;
        _toggleInteractableHotkey = general.ToggleInteractableHotkey;
        _bringToTopHotkey = general.BringToTopHotkey;

        // Sounds
        Sound = string.IsNullOrEmpty(general.ChatNotificationSound) ? "None" : general.ChatNotificationSound;
        _volumePercent = (int)Math.Round(general.OutputVolume * 100);
        SoundDeviceId = general.DeviceID;
        SoundDeviceName = general.DeviceName ?? string.Empty;
        _soundFolder = string.IsNullOrEmpty(general.SoundClipsFolder) ? "Default" : general.SoundClipsFolder;

        // App
        _checkForUpdates = general.CheckForUpdates;
        AllowMultipleInstances = general.AllowMultipleInstances;

        _loadedMyList = MyList.ToArray();
        _loadedBlockedPeople = BlockedPeople.ToArray();
        _loaded = (SettingsDraft)MemberwiseClone();
    }

    // --- Chat ---------------------------------------------------------------------------------------

    public ChatTypes ChatType
    {
        get => _chatType;
        // Everything else depends on the chat type: what each page shows, and which channel and bot setting are in use.
        set { if (_chatType != value) { _chatType = value; Changed(string.Empty); } }
    }

    public bool IsNativeChat => ChatType == ChatTypes.NativeChat;
    public bool IsTwitchPopout => ChatType == ChatTypes.TwitchPopout;
    public bool IsCustomUrl => ChatType == ChatTypes.CustomURL;
    public bool IsKapChat => ChatType == ChatTypes.KapChat;
    public bool HasChannel => !IsCustomUrl;
    public bool HasTwitchAccount => IsNativeChat || IsKapChat;
    public bool HasWordFilters => !IsKapChat;

    /// <summary>The app only displays these pages. It can't filter their messages or play a sound for them.</summary>
    public bool IsOutsidePage => IsTwitchPopout || IsCustomUrl;

    public string ChatTypeNote => ChatType switch
    {
        ChatTypes.TwitchPopout => "Twitch's own chat page, with the extensions you pick below.",
        ChatTypes.CustomURL => "Any web page, for example a chat page from another service.",
        ChatTypes.KapChat => "The old chat page from nightdev.com. NativeChat replaces it and gets the updates.",
        _ => "The chat that comes with the app. Shows BetterTTV, 7TV and FrankerFaceZ emotes."
    };

    /// <summary>
    /// NativeChat and the other chat types each save a channel, and older versions could leave them different.
    /// Until the user types a channel this shows the one the selected chat type uses. After that it's saved for all of them.
    /// </summary>
    public string Channel
    {
        get
        {
            if (_editedChannel != null) return _editedChannel;

            string mine = IsNativeChat ? _savedNativeChatChannel : _savedUsername;
            string other = IsNativeChat ? _savedUsername : _savedNativeChatChannel;
            return mine.Length > 0 ? mine : other;
        }
        set
        {
            if (value == Channel) return;
            _editedChannel = value;
            Changed();
        }
    }

    public string CustomUrl
    {
        get => _customUrl;
        set
        {
            Set(ref _customUrl, value);
            Changed(nameof(CustomUrlProblem));
        }
    }

    public string CustomUrlProblem =>
        CustomUrl.Trim().Length == 0 || Uri.TryCreate(CustomUrl.Trim(), UriKind.Absolute, out _)
            ? null
            : "This isn't a full address. It usually starts with https://";

    public bool ShowRedemptions { get; set; }
    public bool BetterTtv { get; set; }
    public bool BetterTtvEmoteMenu { get; set; }
    public bool SevenTv { get; set; }
    public bool FrankerFaceZ { get; set; }

    // --- Appearance ---------------------------------------------------------------------------------

    /// <summary>Index into KapChat.Themes. 0 is no theme, where the look comes only from the custom CSS.</summary>
    public int KapChatTheme
    {
        get => _kapChatTheme;
        set
        {
            if (_kapChatTheme == value) return;
            _kapChatTheme = value;
            Changed();

            // Without a theme there's nothing to see but plain text, so start from some basic CSS.
            // It's taken out again if the user picks another theme without changing it.
            if (value == 0 && CustomCss.Length == 0)
                CustomCss = CustomCSS_Defaults.NoneTheme_CustomCSS;
            else if (value != 0 && _loaded.CustomCss.Length == 0 && CustomCss == CustomCSS_Defaults.NoneTheme_CustomCSS)
                CustomCss = string.Empty;
        }
    }

    public bool FadeChat { get => _fadeChat; set => Set(ref _fadeChat, value); }
    public int FadeSeconds { get; set; }

    /// <summary>Used by KapChat and Custom URL, which share one saved value.</summary>
    public string CustomCss { get => _customCss; set => Set(ref _customCss, value); }

    public bool UseDefaultPopoutCss
    {
        get => _useDefaultPopoutCss;
        set
        {
            if (_useDefaultPopoutCss == value) return;
            _useDefaultPopoutCss = value;

            // Start editing from the default CSS, and forget it again if the user changes their mind.
            if (!value && _popoutCss.Length == 0)
                _popoutCss = CustomCSS_Defaults.TwitchPopoutChat;
            else if (value && _loaded._popoutCss.Length == 0 && _popoutCss == CustomCSS_Defaults.TwitchPopoutChat)
                _popoutCss = string.Empty;

            Changed();
            Changed(nameof(PopoutCss));
        }
    }

    /// <summary>The CSS in use. While the default is selected this shows the default, and can't be changed.</summary>
    public string PopoutCss
    {
        get => UseDefaultPopoutCss ? CustomCSS_Defaults.TwitchPopoutChat : _popoutCss;
        set
        {
            if (UseDefaultPopoutCss || _popoutCss == value) return;
            _popoutCss = value;
            Changed();
        }
    }

    // --- Filters ------------------------------------------------------------------------------------

    public WhoToShow WhoToShow
    {
        get => _whoToShow;
        set
        {
            if (_whoToShow == value) return;
            _whoToShow = value;
            Changed();
            Changed(nameof(UsesMyList));
            Changed(nameof(UsesHighlight));
        }
    }

    public bool UsesMyList => WhoToShow != WhoToShow.Everyone;
    public bool UsesHighlight => WhoToShow == WhoToShow.HighlightMyList;
    public ObservableCollection<string> MyList { get; }
    public bool AllMods { get; set; }
    public bool AllVips { get; set; }
    public Color MyListColor { get; set; }
    public Color ModsColor { get; set; }
    public Color VipsColor { get; set; }
    public ObservableCollection<string> BlockedPeople { get; }

    /// <summary>
    /// KapChat and NativeChat each save this. Like the channel, it shows the selected chat type's own value until changed.
    /// </summary>
    public bool HideBots
    {
        get => _editedHideBots ?? (IsKapChat ? _savedBlockBotActivity : !_savedShowBots);
        set
        {
            if (value == HideBots) return;
            _editedHideBots = value;
            Changed();
        }
    }

    public bool HideCommands { get; set; }

    /// <summary>A regular expression. NativeChat runs it, so the settings window checks it with the browser first.</summary>
    public string BlockedWords { get; set; }

    // --- Overlay ------------------------------------------------------------------------------------

    public int ZoomPercent { get => _zoomPercent; set => Set(ref _zoomPercent, value); }
    public int OpacityPercent { get => _opacityPercent; set => Set(ref _opacityPercent, value); }
    public bool AllowInteraction { get; set; }
    public bool HideTaskbarIcon { get; set; }
    public Hotkey ToggleBordersHotkey { get => _toggleBordersHotkey; set => SetHotkey(ref _toggleBordersHotkey, value); }
    public Hotkey ToggleInteractableHotkey { get => _toggleInteractableHotkey; set => SetHotkey(ref _toggleInteractableHotkey, value); }
    public Hotkey BringToTopHotkey { get => _bringToTopHotkey; set => SetHotkey(ref _bringToTopHotkey, value); }

    /// <summary>Only one action can own a key combination, so using one twice leaves the second action without a hotkey.</summary>
    public bool HasDuplicateHotkeys =>
        new[] { ToggleBordersHotkey, ToggleInteractableHotkey, BringToTopHotkey }
            .Where(hotkey => hotkey != null && hotkey.Key != System.Windows.Input.Key.None)
            .GroupBy(hotkey => (hotkey.Key, hotkey.Modifiers))
            .Any(group => group.Count() > 1);

    // --- Sounds -------------------------------------------------------------------------------------

    /// <summary>A file name in the sound folder, or "None".</summary>
    public string Sound { get; set; }
    public int VolumePercent { get => _volumePercent; set => Set(ref _volumePercent, value); }
    public int SoundDeviceId { get; set; }
    public string SoundDeviceName { get; set; }

    /// <summary>A folder, or "Default" for the sounds that come with the app.</summary>
    public string SoundFolder { get => _soundFolder; set => Set(ref _soundFolder, value); }

    // --- App ----------------------------------------------------------------------------------------

    public bool CheckForUpdates { get => _checkForUpdates; set => Set(ref _checkForUpdates, value); }
    public bool AllowMultipleInstances { get; set; }

    /// <summary>
    /// The update prompt can turn off the daily check while this window is open. Show that, unless the user changed it here.
    /// </summary>
    public void RefreshCheckForUpdates()
    {
        if (CheckForUpdates == _loaded.CheckForUpdates)
            CheckForUpdates = _loaded._checkForUpdates = _settings.GeneralSettings.CheckForUpdates;
    }

    // --- The NativeChat Appearance page -------------------------------------------------------------

    /// <summary>
    /// The settings for the Appearance page's window.appSettings, with the changes made in this window so far.
    /// </summary>
    public string GetNativeChatJson()
    {
        JsonObject json = JsonSerializer.SerializeToNode(_settings.jChatSettings).AsObject();
        MergeAppearance(json);
        json["channel"] = Channel;
        json["showBots"] = !HideBots;
        json["hideCommands"] = HideCommands;
        json["regex"] = BlockedWords;
        json["blockedUsers"] = string.Join(",", BlockedPeople).ToLowerInvariant();
        return json.ToJsonString();
    }

    /// <summary>
    /// Takes over what the user picked on the Appearance page. Only appearance settings are used, and only those
    /// the page sent: it leaves out (or sends null for) options that are switched off, and those keep their saved value.
    /// Returns false, and changes nothing, if the page sent something unusable.
    /// </summary>
    public bool ApplyAppearanceJson(string json)
    {
        try
        {
            if (JsonNode.Parse(json) is not JsonObject sent) return false;

            var appearance = new JsonObject();
            foreach (string key in AppearanceKeys)
            {
                if (sent[key] is JsonNode value)
                    appearance[key] = value.DeepClone();
            }

            // Make sure the values have the right types before accepting any of them.
            appearance.Deserialize<jChatConfig>();

            _appearance = appearance;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private void MergeAppearance(JsonObject target)
    {
        if (_appearance == null) return;
        foreach (var (key, value) in _appearance)
            target[key] = value.DeepClone();
    }

    // --- Save ---------------------------------------------------------------------------------------

    /// <summary>
    /// Writes the changes to the real settings and to disk. Call it once, then throw the draft away.
    /// </summary>
    public void Save()
    {
        GeneralSettings general = _settings.GeneralSettings;

        // Appearance first: it replaces the jChatSettings object.
        if (_appearance != null)
        {
            JsonObject json = JsonSerializer.SerializeToNode(_settings.jChatSettings).AsObject();
            MergeAppearance(json);
            _settings.jChatSettings = json.Deserialize<jChatConfig>();
        }
        jChatConfig nativeChat = _settings.jChatSettings;

        // Chat
        general.ChatType = (int)ChatType;
        string channel = CleanChannel(Channel);
        if (_editedChannel != null || (!IsNativeChat && string.IsNullOrEmpty(general.Username)))
            general.Username = channel;
        if (_editedChannel != null || (IsNativeChat && string.IsNullOrEmpty(nativeChat.Channel)))
            nativeChat.Channel = channel;
        Write(_loaded.CustomUrl, CustomUrl, value => general.CustomURL = value.Trim());
        Write(_loaded.ShowRedemptions, ShowRedemptions, value => general.RedemptionsEnabled = value);
        Write(_loaded.BetterTtv, BetterTtv, value => general.BetterTtv = value);
        Write(_loaded.BetterTtvEmoteMenu, BetterTtvEmoteMenu, value => general.BetterTtv_AdvEmoteMenu = value);
        Write(_loaded.SevenTv, SevenTv, value => general.BetterTtv_7tv = value);
        Write(_loaded.FrankerFaceZ, FrankerFaceZ, value => general.FrankerFaceZ = value);

        // Appearance of the chat types that don't use the web page
        Write(_loaded.KapChatTheme, KapChatTheme, value => general.ThemeIndex = value);
        Write(_loaded.FadeChat, FadeChat, value => general.FadeChat = value);
        // Old files can have something here that isn't a number, which KapChat can't use.
        if (FadeSeconds != _loaded.FadeSeconds || (FadeChat && ParseFadeTime(general.FadeTime) == null))
            general.FadeTime = FadeSeconds.ToString(CultureInfo.InvariantCulture);
        Write(_loaded.CustomCss, CustomCss, value => general.CustomCSS = string.IsNullOrWhiteSpace(value) ? string.Empty : value);
        Write(_loaded.UseDefaultPopoutCss, UseDefaultPopoutCss, value => general.UseDefaultTwitchPopoutCSS = value);
        Write(_loaded._popoutCss, _popoutCss, value => general.TwitchPopoutCSS = value);

        // Filters
        Write(_loaded.WhoToShow, WhoToShow, value =>
        {
            general.HighlightUsersChat = value == WhoToShow.HighlightMyList;
            general.AllowedUsersOnlyChat = value == WhoToShow.OnlyMyList;
        });
        if (!MyList.SequenceEqual(_loadedMyList))
        {
            var list = new StringCollection();
            list.AddRange(MyList.ToArray());
            general.AllowedUsersList = list;
        }
        Write(_loaded.AllMods, AllMods, value => general.FilterAllowAllMods = value);
        Write(_loaded.AllVips, AllVips, value => general.FilterAllowAllVIPs = value);
        Write(_loaded.MyListColor, MyListColor, value => general.ChatHighlightColor = value);
        Write(_loaded.ModsColor, ModsColor, value => general.ChatHighlightModsColor = value);
        Write(_loaded.VipsColor, VipsColor, value => general.ChatHighlightVIPsColor = value);
        if (!BlockedPeople.SequenceEqual(_loadedBlockedPeople))
            _settings.SetBlockedPeople(BlockedPeople);
        if (_editedHideBots is bool hideBots)
        {
            general.BlockBotActivity = hideBots;
            nativeChat.ShowBots = !hideBots;
        }
        Write(_loaded.HideCommands, HideCommands, value => nativeChat.HideCommands = value);
        Write(_loaded.BlockedWords, BlockedWords, value => nativeChat.Regex = value);

        // Overlay
        Write(_loaded.ZoomPercent, ZoomPercent, value => general.ZoomLevel = value / 100.0);
        Write(_loaded.OpacityPercent, OpacityPercent, value => general.OpacityLevel = (byte)Math.Round(value / 100.0 * 255));
        Write(_loaded.AllowInteraction, AllowInteraction, value => general.AllowInteraction = value);
        Write(_loaded.HideTaskbarIcon, HideTaskbarIcon, value => general.HideTaskbarIcon = value);
        Write(_loaded.ToggleBordersHotkey, ToggleBordersHotkey, value => general.ToggleBordersHotkey = value);
        Write(_loaded.ToggleInteractableHotkey, ToggleInteractableHotkey, value => general.ToggleInteractableHotkey = value);
        Write(_loaded.BringToTopHotkey, BringToTopHotkey, value => general.BringToTopHotkey = value);

        // Sounds
        Write(_loaded.Sound, Sound, value => general.ChatNotificationSound = value);
        Write(_loaded.VolumePercent, VolumePercent, value => general.OutputVolume = value / 100f);
        Write((_loaded.SoundDeviceId, _loaded.SoundDeviceName), (SoundDeviceId, SoundDeviceName), value =>
            (general.DeviceID, general.DeviceName) = value);
        Write(_loaded.SoundFolder, SoundFolder, value => general.SoundClipsFolder = value);

        // App
        Write(_loaded.CheckForUpdates, CheckForUpdates, value => general.CheckForUpdates = value);
        Write(_loaded.AllowMultipleInstances, AllowMultipleInstances, value => general.AllowMultipleInstances = value);

        // NativeChat reads its filters and highlight colors from jChatSettings.
        _settings.SyncJChatSettings();
        _settings.Persist();
    }

    /// <summary>
    /// Saves the channel someone entered in the first-run setup. Custom URL can't show a channel, so that changes to NativeChat.
    /// </summary>
    public static void SaveChannel(AppSettings settings, string channel)
    {
        var draft = new SettingsDraft(settings);
        if (draft.IsCustomUrl)
            draft.ChatType = ChatTypes.NativeChat;
        draft.Channel = channel;
        draft.Save();
    }

    private static void Write<T>(T loaded, T now, Action<T> write)
    {
        if (!EqualityComparer<T>.Default.Equals(loaded, now))
            write(now);
    }

    /// <summary>
    /// Accepts what people paste: "@name" and "https://www.twitch.tv/name" both become "name".
    /// </summary>
    public static string CleanChannel(string text)
    {
        string name = (text ?? string.Empty).Trim();
        name = name.Split('?', '#')[0].TrimEnd('/');
        return name.Split('/').Last().TrimStart('@').Trim();
    }

    private static int? ParseFadeTime(string text)
    {
        return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int seconds) && seconds > 0
            ? seconds
            : null;
    }

    private void Set<T>(ref T field, T value, [CallerMemberName] string name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        Changed(name);
    }

    private void SetHotkey(ref Hotkey field, Hotkey value, [CallerMemberName] string name = null)
    {
        Set(ref field, value, name);
        Changed(nameof(HasDuplicateHotkeys));
    }

    private void Changed([CallerMemberName] string name = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
