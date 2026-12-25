using System.Collections.ObjectModel;
using System.IO;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Windows.Input;
using System.Windows.Media;
using TransparentTwitchChatWPF.View.Settings;

namespace TransparentTwitchChatWPF.Tests;

[TestClass]
public class SettingsDraftTests
{
    private const string General = """
    {
      "Username": "popoutname", "ChatType": 0, "SettingsVersion": 2, "NativeChatVersion": "1.0.8",
      "CustomURL": "https://example.com/my-saved-page", "CustomCSS": "p { color: red; }",
      "TwitchPopoutCSS": "b { color: blue; }", "UseDefaultTwitchPopoutCSS": false,
      "BlockBotActivity": true, "ZoomLevel": 1.3500000000000003, "OpacityLevel": 77, "OutputVolume": 0.333,
      "AutoHideBorders": true, "EnableTrayIcon": false, "ConfirmClose": false, "VersionTracker": 0.96,
      "CustomWindows": [ "https://example.com/widget" ], "OAuthToken": "not-a-real-token", "ChannelID": "123",
      "AllowedUsersList": [ "Friend" ], "BlockedUsersList": [ "Troll" ], "DeviceID": 2, "DeviceName": "Speakers"
    }
    """;

    private const string NativeChat = """
    { "Channel": "nativename", "ShowBots": true, "BlockedUsers": "troll", "Regex": "spoiler", "Size": 3, "Font": "Comic Sans",
      "PronounSingleColor1": "#111111", "MessageImage": "https://example.com/a.png" }
    """;

    private static SettingsFolder SavedSettings()
    {
        var folder = new SettingsFolder();
        folder.WriteSettings(General, NativeChat);
        folder.Open().Persist(); // the first save fills in settings that weren't in the file
        return folder;
    }

    // Every setting a page can change. A new property has to be added here, or EverySettingIsTested fails.
    private static readonly Dictionary<string, object> Changes = new()
    {
        [nameof(SettingsDraft.ChatType)] = ChatTypes.KapChat,
        [nameof(SettingsDraft.Channel)] = "newname",
        [nameof(SettingsDraft.CustomUrl)] = "https://example.com/other",
        [nameof(SettingsDraft.ShowRedemptions)] = true,
        [nameof(SettingsDraft.BetterTtv)] = false,
        [nameof(SettingsDraft.BetterTtvEmoteMenu)] = false,
        [nameof(SettingsDraft.SevenTv)] = false,
        [nameof(SettingsDraft.FrankerFaceZ)] = false,
        [nameof(SettingsDraft.KapChatTheme)] = 5,
        [nameof(SettingsDraft.FadeChat)] = true,
        [nameof(SettingsDraft.FadeSeconds)] = 33,
        [nameof(SettingsDraft.CustomCss)] = "i { color: green; }",
        [nameof(SettingsDraft.PopoutCss)] = "u { color: pink; }",
        [nameof(SettingsDraft.UseDefaultPopoutCss)] = true,
        [nameof(SettingsDraft.WhoToShow)] = WhoToShow.OnlyMyList,
        [nameof(SettingsDraft.AllMods)] = true,
        [nameof(SettingsDraft.AllVips)] = true,
        [nameof(SettingsDraft.MyListColor)] = Color.FromArgb(1, 2, 3, 4),
        [nameof(SettingsDraft.ModsColor)] = Color.FromArgb(5, 6, 7, 8),
        [nameof(SettingsDraft.VipsColor)] = Color.FromArgb(9, 10, 11, 12),
        [nameof(SettingsDraft.HideBots)] = true,
        [nameof(SettingsDraft.HideCommands)] = true,
        [nameof(SettingsDraft.BlockedWords)] = "secret|hidden",
        [nameof(SettingsDraft.ZoomPercent)] = 150,
        [nameof(SettingsDraft.OpacityPercent)] = 60,
        [nameof(SettingsDraft.AllowInteraction)] = false,
        [nameof(SettingsDraft.HideTaskbarIcon)] = true,
        [nameof(SettingsDraft.ToggleBordersHotkey)] = new Hotkey(Key.F5, ModifierKeys.Shift),
        [nameof(SettingsDraft.ToggleInteractableHotkey)] = null,
        [nameof(SettingsDraft.BringToTopHotkey)] = new Hotkey(Key.F6, ModifierKeys.None),
        [nameof(SettingsDraft.Sound)] = "Alert 2.wav",
        [nameof(SettingsDraft.VolumePercent)] = 45,
        [nameof(SettingsDraft.SoundDeviceId)] = -1,
        [nameof(SettingsDraft.SoundDeviceName)] = "Default",
        [nameof(SettingsDraft.SoundFolder)] = @"C:\Sounds",
        [nameof(SettingsDraft.CheckForUpdates)] = false,
        [nameof(SettingsDraft.AllowMultipleInstances)] = true,
    };

    public static IEnumerable<object[]> SettingNames => Changes.Keys.Select(name => new object[] { name });

    [TestMethod]
    public void EverySettingIsTested()
    {
        var settable = typeof(SettingsDraft).GetProperties().Where(p => p.SetMethod?.IsPublic == true).Select(p => p.Name);
        CollectionAssert.AreEquivalent(settable.ToList(), Changes.Keys.ToList());
    }

    [TestMethod]
    [DynamicData(nameof(SettingNames))]
    public void EachSettingSurvivesSaveAndRestart(string name)
    {
        using SettingsFolder folder = SavedSettings();
        PropertyInfo property = typeof(SettingsDraft).GetProperty(name);
        Assert.AreNotEqual(Text(property, new SettingsDraft(folder.Open())), Text(Changes[name]), "the test has to change something");

        AppSettings restarted = folder.EditAndRestart(draft => property.SetValue(draft, Changes[name]));

        Assert.AreEqual(Text(Changes[name]), Text(property, new SettingsDraft(restarted)));
    }

    [TestMethod]
    public void AllSettingsTogetherSurviveSaveAndRestart()
    {
        using SettingsFolder folder = SavedSettings();

        AppSettings restarted = folder.EditAndRestart(draft =>
        {
            foreach (var (name, value) in Changes)
                typeof(SettingsDraft).GetProperty(name).SetValue(draft, value);
            draft.MyList.Add("Pal");
            draft.BlockedPeople.Add("Spammer");
        });

        var after = new SettingsDraft(restarted);
        foreach (var (name, value) in Changes.Where(c => c.Key != nameof(SettingsDraft.PopoutCss))) // shows the default while that's selected
            Assert.AreEqual(Text(value), Text(typeof(SettingsDraft).GetProperty(name), after), name);
        CollectionAssert.AreEqual(new[] { "Friend", "Pal" }, after.MyList);
        CollectionAssert.AreEqual(new[] { "Troll", "Spammer" }, after.BlockedPeople);
        Assert.AreEqual("u { color: pink; }", restarted.GeneralSettings.TwitchPopoutCSS);
    }

    [TestMethod]
    public void CancelChangesNothing()
    {
        using SettingsFolder folder = SavedSettings();
        AppSettings settings = folder.Open();
        settings.Persist();
        string before = File.ReadAllText(folder.File);

        var draft = new SettingsDraft(settings);
        foreach (var (name, value) in Changes)
            typeof(SettingsDraft).GetProperty(name).SetValue(draft, value);
        draft.MyList.Clear();
        draft.BlockedPeople.Add("Spammer");
        Assert.IsTrue(draft.ApplyAppearanceJson("""{ "size": 1 }"""));

        // A Twitch login, a widget or closing the app saves everything, and must not pick up the edits.
        settings.Persist();
        Assert.AreEqual(before, File.ReadAllText(folder.File));
    }

    [TestMethod]
    public void SavingWithoutEditsChangesNothing()
    {
        using SettingsFolder folder = SavedSettings();
        AppSettings settings = folder.Open();
        settings.SyncJChatSettings(); // what NativeChat does whenever it loads
        settings.Persist();
        string before = File.ReadAllText(folder.File);

        new SettingsDraft(settings).Save();

        Assert.AreEqual(before, File.ReadAllText(folder.File));
    }

    [TestMethod]
    public void SwitchingChatTypesKeepsWhatWasSaved()
    {
        using SettingsFolder folder = SavedSettings();

        foreach (ChatTypes last in Enum.GetValues<ChatTypes>())
        {
            GeneralSettings general = folder.EditAndRestart(draft =>
            {
                foreach (ChatTypes type in Enum.GetValues<ChatTypes>())
                {
                    draft.ChatType = type;
                    Assert.AreEqual(type == ChatTypes.NativeChat ? "nativename" : "popoutname", draft.Channel);
                    Assert.AreEqual(type == ChatTypes.KapChat, draft.HideBots);
                }
                draft.ChatType = last;
            }).GeneralSettings;

            Assert.AreEqual((int)last, general.ChatType);
            Assert.AreEqual("https://example.com/my-saved-page", general.CustomURL);
            Assert.AreEqual("p { color: red; }", general.CustomCSS);
            Assert.AreEqual("b { color: blue; }", general.TwitchPopoutCSS);
            Assert.IsFalse(general.UseDefaultTwitchPopoutCSS);
            Assert.AreEqual("popoutname", general.Username);
            Assert.IsTrue(general.BlockBotActivity);

            jChatConfig nativeChat = folder.Open().jChatSettings;
            Assert.AreEqual("nativename", nativeChat.Channel);
            Assert.IsTrue(nativeChat.ShowBots);
        }
    }

    [TestMethod]
    public void TypingAChannelSavesItForEveryChatType()
    {
        using SettingsFolder folder = SavedSettings();
        AppSettings settings = folder.EditAndRestart(draft =>
        {
            draft.Channel = " https://www.twitch.tv/NewName?ref=x ";
            draft.ChatType = ChatTypes.TwitchPopout;
            Assert.AreEqual(" https://www.twitch.tv/NewName?ref=x ", draft.Channel);
        });

        Assert.AreEqual("NewName", settings.GeneralSettings.Username);
        Assert.AreEqual("NewName", settings.jChatSettings.Channel);
    }

    [TestMethod]
    public void AnEmptyChannelUsesTheOtherSavedOne()
    {
        using var folder = new SettingsFolder();
        folder.WriteSettings("""{ "Username": "", "SettingsVersion": 2 }""", """{ "Channel": "somebody" }""");

        AppSettings settings = folder.EditAndRestart(draft => draft.ChatType = ChatTypes.TwitchPopout);

        Assert.AreEqual("somebody", settings.GeneralSettings.Username);
    }

    [TestMethod]
    [DataRow("somebody", "somebody")]
    [DataRow("@somebody", "somebody")]
    [DataRow("twitch.tv/somebody/", "somebody")]
    [DataRow("  ", "")]
    [DataRow(null, "")]
    public void CleansUpAPastedChannel(string text, string expected)
    {
        Assert.AreEqual(expected, SettingsDraft.CleanChannel(text));
    }

    [TestMethod]
    public void ChangesTheAppMakesWhileTheWindowIsOpenSurviveSave()
    {
        using SettingsFolder folder = SavedSettings();
        AppSettings settings = folder.Open();
        var draft = new SettingsDraft(settings) { HideCommands = true };

        settings.GeneralSettings.OAuthToken = "new-login";
        settings.GeneralSettings.ChannelID = "456";
        settings.GeneralSettings.CustomWindows.Add("https://example.com/new-widget");
        settings.GeneralSettings.CheckForUpdates = false;
        draft.RefreshCheckForUpdates();
        Assert.IsFalse(draft.CheckForUpdates);
        draft.Save();

        GeneralSettings general = folder.Open().GeneralSettings;
        Assert.AreEqual("new-login", general.OAuthToken);
        Assert.AreEqual("456", general.ChannelID);
        Assert.AreEqual(2, general.CustomWindows.Count);
        Assert.IsFalse(general.CheckForUpdates);
        Assert.IsTrue(folder.Open().jChatSettings.HideCommands);
    }

    [TestMethod]
    public void AppearanceTakesOnlyAppearanceSettings()
    {
        using SettingsFolder folder = SavedSettings();
        AppSettings settings = folder.EditAndRestart(draft =>
        {
            draft.BlockedWords = "mine";
            Assert.IsTrue(draft.ApplyAppearanceJson("""
            { "size": 2, "scale": 1.5, "smallCaps": true, "pronounSingleColor1": null, "messageImage": null, "unknown": 1,
              "channel": "wrong", "showBots": false, "hideCommands": true, "regex": "wrong", "blockedUsers": "wrong" }
            """));
        });

        jChatConfig nativeChat = settings.jChatSettings;
        Assert.AreEqual(2, nativeChat.Size);
        Assert.AreEqual(1.5f, nativeChat.Scale);
        Assert.IsTrue(nativeChat.SmallCaps);
        Assert.AreEqual("Comic Sans", nativeChat.Font, "not sent, so not changed");
        Assert.AreEqual("#111111", nativeChat.PronounSingleColor1);
        Assert.AreEqual("https://example.com/a.png", nativeChat.MessageImage);
        Assert.AreEqual("nativename", nativeChat.Channel);
        Assert.IsTrue(nativeChat.ShowBots);
        Assert.IsFalse(nativeChat.HideCommands);
        Assert.AreEqual("mine", nativeChat.Regex);
        Assert.AreEqual("troll", nativeChat.BlockedUsers);
    }

    // The page still sends these, but they're edited in this window, so its copies can be out of date.
    [TestMethod]
    [DataRow("channel", "\"wrong\"")]
    [DataRow("showBots", "false")]
    [DataRow("hideCommands", "true")]
    [DataRow("regex", "\"wrong\"")]
    [DataRow("blockedUsers", "\"wrong\"")]
    [DataRow("customCSS", "\"wrong\"")]
    public void AppearanceCannotChangeOtherSettings(string key, string value)
    {
        using SettingsFolder folder = SavedSettings();
        AppSettings settings = folder.Open();
        settings.SyncJChatSettings();
        settings.Persist();
        string before = File.ReadAllText(folder.File);

        folder.EditAndRestart(draft => Assert.IsTrue(draft.ApplyAppearanceJson($"{{ \"{key}\": {value} }}")));

        Assert.AreEqual(before, File.ReadAllText(folder.File));
    }

    [TestMethod]
    [DataRow("null")]
    [DataRow("[]")]
    [DataRow("{ \"size\": \"big\" }")]
    [DataRow("oops")]
    public void UnusableAppearanceDataIsIgnored(string json)
    {
        using SettingsFolder folder = SavedSettings();
        AppSettings settings = folder.EditAndRestart(draft => Assert.IsFalse(draft.ApplyAppearanceJson(json)));
        Assert.AreEqual(3, settings.jChatSettings.Size);
    }

    [TestMethod]
    public void TheAppearancePageGetsUnsavedChanges()
    {
        using SettingsFolder folder = SavedSettings();
        var draft = new SettingsDraft(folder.Open()) { Channel = "newname", HideBots = true, BlockedWords = "a\"b" };

        JsonNode json = JsonNode.Parse(draft.GetNativeChatJson());

        Assert.AreEqual("newname", (string)json["channel"]);
        Assert.IsFalse((bool)json["showBots"]);
        Assert.AreEqual("a\"b", (string)json["regex"]);
        Assert.AreEqual("troll", (string)json["blockedUsers"]);
        Assert.AreEqual(3, (int)json["size"]);
        Assert.IsFalse(json.ToJsonString().Contains("not-a-real-token"));
    }

    [TestMethod]
    public void StarterCssGoesAwayWhenNotWanted()
    {
        using var folder = new SettingsFolder();
        GeneralSettings general = folder.EditAndRestart(draft =>
        {
            draft.KapChatTheme = 0;
            Assert.AreEqual(CustomCSS_Defaults.NoneTheme_CustomCSS, draft.CustomCss);
            draft.KapChatTheme = 4;
            draft.UseDefaultPopoutCss = false;
            Assert.AreEqual(CustomCSS_Defaults.TwitchPopoutChat, draft.PopoutCss);
            draft.UseDefaultPopoutCss = true;
        }).GeneralSettings;

        Assert.AreEqual(string.Empty, general.CustomCSS);
        Assert.AreEqual(string.Empty, general.TwitchPopoutCSS);
    }

    [TestMethod]
    public void FadeTimeIsUsableOnceFadeIsOn()
    {
        using var folder = new SettingsFolder();
        folder.WriteSettings("""{ "FadeTime": "false", "SettingsVersion": 2 }""");

        Assert.AreEqual("false", folder.EditAndRestart(draft => draft.HideCommands = true).GeneralSettings.FadeTime);
        Assert.AreEqual("120", folder.EditAndRestart(draft => draft.FadeChat = true).GeneralSettings.FadeTime);
    }

    [TestMethod]
    public void AnUnknownChatTypeFallsBackToNativeChat()
    {
        using var folder = new SettingsFolder();
        folder.WriteSettings("""{ "ChatType": 9, "SettingsVersion": 2 }""");

        Assert.AreEqual((int)ChatTypes.NativeChat, folder.EditAndRestart(draft => { }).GeneralSettings.ChatType);
    }

    [TestMethod]
    public void WarnsAboutOneHotkeyUsedTwice()
    {
        using var folder = new SettingsFolder();
        var draft = new SettingsDraft(folder.Open());
        Assert.IsFalse(draft.HasDuplicateHotkeys);

        draft.BringToTopHotkey = new Hotkey(Key.F9, ModifierKeys.Control | ModifierKeys.Alt);
        Assert.IsTrue(draft.HasDuplicateHotkeys);

        draft.BringToTopHotkey = draft.ToggleBordersHotkey = null;
        Assert.IsFalse(draft.HasDuplicateHotkeys);
    }

    private static string Text(PropertyInfo property, SettingsDraft draft) => Text(property.GetValue(draft));

    private static string Text(object value) => value?.ToString() ?? "(none)";
}
