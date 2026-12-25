using Jot;
using Jot.Storage;
using System.Collections.Specialized;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows.Input;
using TransparentTwitchChatWPF.Helpers;
using Application = System.Windows.Application;
using Color = System.Windows.Media.Color;

namespace TransparentTwitchChatWPF;

public class AppSettings
{
    public Tracker Tracker;
    public GeneralSettings GeneralSettings { get; set; }
    public jChatConfig jChatSettings { get; set; }

    public string UserDataFolder;

    private bool _isInitialized = false;

    // Whether settings existed on disk before this run (AppSettings.json or the legacy format).
    // Used to tell a fresh install apart from settings written by an older version.
    private readonly bool _hadExistingSettings;

    /// <summary>
    /// Settings schema version. Bump this and add a step to MigrateSettingsSchema when
    /// the meaning of a persisted value changes.
    /// 1 = ChatTypes renumbered for NativeChat (NativeChat = 0, TwitchPopout = 1, KapChat = 2, CustomURL = 3).
    /// 2 = GeneralSettings.BlockedUsersList and jChatSettings.BlockedUsers hold the same names.
    /// </summary>
    public const int CurrentSettingsVersion = 2;

    public void Init()
    {
        if (_isInitialized) return;
        _isInitialized = true;

        Load();

        Application.Current.Exit += (s, e) => {
            this.Tracker.Persist(this);
            this.Tracker.StopTracking(this);
        };
    }

    /// <summary>
    /// Reads the saved settings and upgrades them if an older version wrote them.
    /// </summary>
    public void Load()
    {
        BackUpUnreadableSettings();

        this.Tracker.Configure(this)
            .Properties<AppSettings>(w => new { w.GeneralSettings, w.jChatSettings })
            .Id(w => w.GetType().Name, null, false);

        this.Tracker.Track(this);

        FillInMissingValues();
        MigrateSettingsSchema();
    }

    /// <summary>
    /// If AppSettings.json can't be read, Jot starts from the defaults and the next save replaces the file.
    /// Keep a copy, so a damaged file or one bad value doesn't cost someone their whole setup.
    /// </summary>
    private void BackUpUnreadableSettings()
    {
        string path = Path.Combine(UserDataFolder, "AppSettings.json");

        try
        {
            if (!File.Exists(path) || new FileInfo(path).Length == 0) return;
            if (this.Tracker.Store.GetData("AppSettings").Count > 0) return;

            File.Copy(path, Path.Combine(UserDataFolder, "AppSettings.damaged.json"), overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Debug.WriteLine($"Could not back up the unreadable settings file: {ex.Message}");
        }
    }

    /// <summary>
    /// Replaces nulls from an incomplete or hand-edited file, which the rest of the app doesn't expect.
    /// A null hotkey is fine: it means the hotkey was cleared.
    /// </summary>
    private void FillInMissingValues()
    {
        this.GeneralSettings ??= new GeneralSettings();
        this.jChatSettings ??= new jChatConfig();

        var general = this.GeneralSettings;
        general.CustomWindows ??= new StringCollection();
        general.AllowedUsersList ??= new StringCollection();
        general.BlockedUsersList ??= new StringCollection();
        general.Username ??= string.Empty;
        general.CustomURL ??= string.Empty;
        general.CustomCSS ??= string.Empty;
        general.TwitchPopoutCSS ??= string.Empty;
        general.jChatURL ??= string.Empty;
        general.FadeTime ??= "120";
        general.ChatNotificationSound ??= "None";
        general.SoundClipsFolder ??= "Default";
        general.DeviceName ??= string.Empty;
    }

    /// <summary>
    /// Upgrades persisted values whose meaning changed between versions.
    /// Runs after Jot has applied the stored values.
    /// </summary>
    private void MigrateSettingsSchema()
    {
        var general = this.GeneralSettings;
        if (general.SettingsVersion >= CurrentSettingsVersion)
            return;

        if (general.SettingsVersion < 1)
        {
            // A fresh install has nothing to migrate.
            // Builds from master before SettingsVersion existed already used the new ChatTypes
            // numbering; they can be recognized because they recorded an installed NativeChat version.
            bool usesLegacyChatTypes = _hadExistingSettings && string.IsNullOrEmpty(general.NativeChatVersion);

            if (usesLegacyChatTypes)
            {
                int oldChatType = general.ChatType;
                general.ChatType = MapLegacyChatType(oldChatType);
                Debug.WriteLine($"Migrated ChatType {oldChatType} -> {general.ChatType}");
            }
        }

        if (general.SettingsVersion < 2)
            SetBlockedPeople(GetBlockedPeople());

        general.SettingsVersion = CurrentSettingsVersion;
        this.Persist();
    }

    /// <summary>
    /// Maps ChatType values saved by v1.1.7 and earlier
    /// (KapChat = 0, TwitchPopout = 1, CustomURL = 2, jCyan = 3) to the current ChatTypes.
    /// KapChat and jCyan users move to NativeChat, which replaces both.
    /// </summary>
    public static int MapLegacyChatType(int legacyChatType)
    {
        return legacyChatType switch
        {
            0 => (int)ChatTypes.NativeChat,   // KapChat (deprecated)
            1 => (int)ChatTypes.TwitchPopout,
            2 => (int)ChatTypes.CustomURL,
            3 => (int)ChatTypes.NativeChat,   // jCyan (hosted Cyan Chat), NativeChat's predecessor
            _ => (int)ChatTypes.NativeChat
        };
    }

    /// <summary>
    /// Everyone blocked in either list, without repeats. GeneralSettings.BlockedUsersList and
    /// jChatSettings.BlockedUsers used to be edited separately, and an older version can still change just one.
    /// </summary>
    public List<string> GetBlockedPeople()
    {
        return this.GeneralSettings.BlockedUsersList.Cast<string>()
            .Append(this.jChatSettings.BlockedUsers)
            .SelectMany(names => (names ?? string.Empty).Split(','))
            .Select(name => name.Trim())
            .Where(name => name.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>
    /// Writes the blocked people to both places, so every chat type and older versions of the app see all of them.
    /// </summary>
    public void SetBlockedPeople(IEnumerable<string> names)
    {
        var list = new StringCollection();
        foreach (string name in names)
            list.Add(name);

        this.GeneralSettings.BlockedUsersList = list;
        // NativeChat compares these with Twitch login names, which are lowercase.
        this.jChatSettings.BlockedUsers = string.Join(",", list.Cast<string>()).ToLowerInvariant();
    }

    public AppSettings()
        : this(AppInfo.IsPortable
                  ? Path.Combine(AppContext.BaseDirectory, "settings")
                  : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TransparentTwitchChatWPF"),
              importOldFormat: !AppInfo.IsPortable)
    {
    }

    public AppSettings(string userDataFolder, bool importOldFormat)
    {
        UserDataFolder = userDataFolder;
        Tracker = new Tracker(new JsonFileStore(UserDataFolder));

        // Attempt to migrate settings from the old format.
        this.GeneralSettings = (importOldFormat ? SettingsMigrator.AttemptMigration(this.Tracker) : null)
            ?? new GeneralSettings();
        this.jChatSettings = new jChatConfig();

        // Checked here because UserDataFolder differs for portable installs.
        _hadExistingSettings =
            File.Exists(Path.Combine(UserDataFolder, "AppSettings.json")) ||
            File.Exists(Path.Combine(UserDataFolder, "GeneralSettings_MainWindow.json"));
    }

    public void Persist()
    {
        this.Tracker.Persist(this);
    }

    public void RevertChanges()
    {
        this.Tracker.Track(this);
    }


    /// <summary>
    /// Deserializes a JSON string into the jChatSettings object and persists the changes.
    /// </summary>
    /// <param name="jsonConfig">The JSON string received from the WebView.</param>
    public void UpdateJChatConfig(string jsonConfig)
    {
        if (string.IsNullOrWhiteSpace(jsonConfig)) return;

        try
        {
            // Use the System.Text.Json serializer to convert the JSON string
            // into a new instance of your jChatConfig class.
            var newSettings = JsonSerializer.Deserialize<jChatConfig>(jsonConfig);

            if (newSettings != null)
            {
                // Replace the existing settings object with the new one.
                this.jChatSettings = newSettings;

                // Don't save the AppSettings just yet
                // We'll call Persist() after the user clicks Save button in the settings dialog.
                //this.Persist();
            }
        }
        catch (JsonException ex)
        {
            // It's good practice to log any errors if the JSON is malformed.
            Debug.WriteLine($"Error deserializing jChatConfig: {ex.Message}");
        }
    }

    public void SyncJChatSettings()
    {
        this.jChatSettings.HighlightUsers   = this.GeneralSettings.HighlightUsersChat;
        this.jChatSettings.AllowedUsersOnly = this.GeneralSettings.AllowedUsersOnlyChat;
        this.jChatSettings.PlaySound = this.GeneralSettings.ChatNotificationSound?.ToLower() != "none";
        this.jChatSettings.FilterAllowAllVIPs = this.GeneralSettings.FilterAllowAllVIPs;
        this.jChatSettings.FilterAllowAllMods = this.GeneralSettings.FilterAllowAllMods;
        this.jChatSettings.CustomCSS = GenerateHighlightCSS();

        List<string> vipList = new List<string>();
        if (this.GeneralSettings.AllowedUsersList != null)
        {
            foreach (string item in this.GeneralSettings.AllowedUsersList)
                vipList.Add(item.ToLowerInvariant());
        }

        List<string> blockList = new List<string>();
        if (this.GeneralSettings.BlockedUsersList != null)
        {
            foreach (string item in this.GeneralSettings.BlockedUsersList)
                blockList.Add(item.ToLowerInvariant());
        }

        this.jChatSettings.Vips = vipList.ToArray();
        this.jChatSettings.BlockList = blockList.ToArray();
    }

    private string GenerateHighlightCSS()
    {
        string css = string.Empty;

        // GeneralSettings.CustomCSS is left out on purpose. It's written for Custom URL pages or KapChat,
        // and the NativeChat settings have no way to see or change it.

        // 1. Default Highlight
        Color c = this.GeneralSettings.ChatHighlightColor;
        float aL = 0.1f;
        float aR = (c.A / 255f);
        string rgbaL = string.Format("rgba({0},{1},{2},{3:0.00})", c.R, c.G, c.B, aL);
        string rgbaR = string.Format("rgba({0},{1},{2},{3:0.00})", c.R, c.G, c.B, aR);

        // Note: Added !important to ensure NativeChat doesn't override the backgrounds
        css += $$"""
        .highlight {
            background: linear-gradient(to right, {{rgbaL}}, {{rgbaR}}) !important;
            border-radius: 4px;
        }
        """;

        // 2. Mods Highlight
        c = this.GeneralSettings.ChatHighlightModsColor;
        aL = 0.1f;
        aR = (c.A / 255f);
        rgbaL = string.Format("rgba({0},{1},{2},{3:0.00})", c.R, c.G, c.B, aL);
        rgbaR = string.Format("rgba({0},{1},{2},{3:0.00})", c.R, c.G, c.B, aR);

        css += $$"""
        
        .highlightMod { 
            background: linear-gradient(to right, {{rgbaL}}, {{rgbaR}}) !important;
            border-radius: 4px;
        }
        """;

        // 3. VIPs Highlight
        c = this.GeneralSettings.ChatHighlightVIPsColor;
        aL = 0.1f;
        aR = (c.A / 255f);
        rgbaL = string.Format("rgba({0},{1},{2},{3:0.00})", c.R, c.G, c.B, aL);
        rgbaR = string.Format("rgba({0},{1},{2},{3:0.00})", c.R, c.G, c.B, aR);

        css += $$"""
        
        .highlightVIP {
            background: linear-gradient(to right, {{rgbaL}}, {{rgbaR}}) !important;
            border-radius: 4px;
        }
        """;

        return css;
    }
}

public class GeneralSettings
{
    public StringCollection CustomWindows { get; set; } = new StringCollection();
    public string Username { get; set; } = string.Empty;
    public bool FadeChat { get; set; } = false;
    public string FadeTime { get; set; } = "120"; // fade time in seconds or "false"
    public bool BlockBotActivity { get; set; } = true;
    public string ChatNotificationSound { get; set; } = "None";
    public int ThemeIndex { get; set; } = 1;
    public string CustomCSS { get; set; } = string.Empty;
    public string TwitchPopoutCSS { get; set; } = string.Empty;
    public bool UseDefaultTwitchPopoutCSS { get; set; } = true;
    public int ChatType { get; set; } = 0;
    public string CustomURL { get; set; } = string.Empty;
    public double ZoomLevel { get; set; } = 1;
    public byte OpacityLevel { get; set; } = 0;
    public bool AutoHideBorders { get; set; } = false;
    public bool EnableTrayIcon { get; set; } = true;
    public bool ConfirmClose { get; set; } = true;
    public bool HideTaskbarIcon { get; set; } = false;
    public bool AllowInteraction { get; set; } = true;
    public double VersionTracker { get; set; } = 0.96;
    public bool HighlightUsersChat { get; set; } = false;
    public bool AllowedUsersOnlyChat { get; set; } = false;
    public bool FilterAllowAllMods { get; set; } = false;
    public bool FilterAllowAllVIPs { get; set; } = false;
    public StringCollection AllowedUsersList { get; set; } = new StringCollection();
    public StringCollection BlockedUsersList { get; set; } = new StringCollection();
    public bool RedemptionsEnabled { get; set; } = false;
    public string ChannelID { get; set; } = string.Empty;
    public string OAuthToken { get; set; } = string.Empty;
    public bool BetterTtv { get; set; } = true;
    public bool BetterTtv_7tv { get; set; } = true;
    public bool BetterTtv_AdvEmoteMenu { get; set; } = true;
    public bool FrankerFaceZ { get; set; } = true;
    public string jChatURL { get; set; } = string.Empty;
    public bool CheckForUpdates { get; set; } = true;
    public DateTime LastUpdateCheck { get; set; } = DateTime.MinValue;
    public Color ChatHighlightColor { get; set; } = Color.FromArgb(150, 245, 245, 0); // Yellow
    public Color ChatHighlightModsColor { get; set; } = Color.FromArgb(150, 0, 173, 3); // Green
    public Color ChatHighlightVIPsColor { get; set; } = Color.FromArgb(150, 219, 51, 179); // Purple
    public float OutputVolume { get; set; } = 1.0f;
    public string DeviceName { get; set; } = string.Empty;
    public int DeviceID { get; set; } = -1;
    public string SoundClipsFolder { get; set; } = "Default";
    public Hotkey ToggleBordersHotkey { get; set; } = new Hotkey(Key.F9, ModifierKeys.Control | ModifierKeys.Alt);
    public Hotkey ToggleInteractableHotkey { get; set; } = new Hotkey(Key.F7, ModifierKeys.Control | ModifierKeys.Alt);
    public Hotkey BringToTopHotkey { get; set; } = new Hotkey(Key.F8, ModifierKeys.Control | ModifierKeys.Alt);
    public bool AllowMultipleInstances { get; set; } = false;
    public string NativeChatVersion { get; set; } = string.Empty;
    public int SettingsVersion { get; set; } = 0; // 0 = written before versioning; see AppSettings.CurrentSettingsVersion
}

public class jChatConfig
{
    [JsonPropertyName("channel")]
    public string Channel { get; set; }

    // Boolean toggles
    [JsonPropertyName("animate")]
    public bool Animate { get; set; } = false;

    [JsonPropertyName("center")] // OLD: centerTheme
    public bool Center { get; set; } = false;

    [JsonPropertyName("sms")] // OLD: smsTheme
    public bool Sms { get; set; } = false;

    [JsonPropertyName("showBots")]
    public bool ShowBots { get; set; } = false;

    [JsonPropertyName("hideCommands")]
    public bool HideCommands { get; set; } = false;

    [JsonPropertyName("hideBadges")]
    public bool HideBadges { get; set; } = false;

    [JsonPropertyName("hidePaints")] // OLD: hide7tvPaints
    public bool HidePaints { get; set; } = false;

    [JsonPropertyName("hideColon")]
    public bool HideColon { get; set; } = false;

    [JsonPropertyName("smallCaps")] // OLD: useSmallCaps
    public bool SmallCaps { get; set; } = false;

    [JsonPropertyName("invert")] // OLD: invertChat
    public bool Invert { get; set; } = false;

    [JsonPropertyName("readable")] // OLD: readableColors
    public bool Readable { get; set; } = false;

    [JsonPropertyName("disableSync")] // OLD: disableEmoteSync
    public bool DisableSync { get; set; } = false;

    [JsonPropertyName("disablePruning")] // OLD: disableMessagePruning
    public bool DisablePruning { get; set; } = false;

    [JsonPropertyName("bigSoloEmotes")] // OLD: bigWhenOnlyEmotes
    public bool BigSoloEmotes { get; set; } = false;

    [JsonPropertyName("showPronouns")]
    public bool ShowPronouns { get; set; } = false;

    // Numeric settings
    [JsonPropertyName("fade")] // OLD: fadeTimeout
    public int Fade { get; set; } = 360;

    [JsonPropertyName("size")] // OLD: textSize
    public int Size { get; set; } = 1;

    [JsonPropertyName("height")] // OLD: lineHeight
    public int Height { get; set; } = 3;

    [JsonPropertyName("weight")] // OLD: textWeight
    public int Weight { get; set; } = 4;

    [JsonPropertyName("stroke")] // OLD: textStroke
    public int Stroke { get; set; } = 0;

    [JsonPropertyName("shadow")] // OLD: textShadow
    public int Shadow { get; set; } = 0;

    [JsonPropertyName("emoteScale")]
    public int EmoteScale { get; set; } = 1;

    [JsonPropertyName("scale")] // OLD: chatScale
    public float Scale { get; set; } = 1.0f;

    // String settings
    [JsonPropertyName("font")]
    public string Font { get; set; } = "0";

    [JsonPropertyName("blockedUsers")]
    public string BlockedUsers { get; set; } = "";

    [JsonPropertyName("nicknameColor")]
    public string NicknameColor { get; set; } = "";

    [JsonPropertyName("regex")] // OLD: regexBlacklist
    public string Regex { get; set; } = "";

    [JsonPropertyName("messageImage")] // OLD: smsMessageImage
    public string MessageImage { get; set; } = "";

    [JsonPropertyName("pronounColorMode")]
    public string PronounColorMode { get; set; } = "default";

    [JsonPropertyName("pronounSingleColor1")]
    public string PronounSingleColor1 { get; set; } = "#a8edea";

    [JsonPropertyName("pronounSingleColor2")]
    public string PronounSingleColor2 { get; set; } = "#fed6e3";

    [JsonPropertyName("pronounCustomColors")]
    public string PronounCustomColors { get; set; } = "{}";

    [JsonPropertyName("highlightUsers")]
    public bool HighlightUsers { get; set; } = false;
    [JsonPropertyName("allowedUsersOnly")]
    public bool AllowedUsersOnly { get; set; } = false;
    [JsonPropertyName("playSound")]
    public bool PlaySound { get; set; } = false;
    [JsonPropertyName("filterAllowAllVIPs")]
    public bool FilterAllowAllVIPs { get; set; } = false;
    [JsonPropertyName("filterAllowAllMods")]
    public bool FilterAllowAllMods { get; set; } = false;
    [JsonPropertyName("vips")]
    public string[] Vips { get; set; }
    [JsonPropertyName("blockList")]
    public string[] BlockList { get; set; }
    [JsonPropertyName("customCSS")]
    public string CustomCSS { get; set; } = "";
}