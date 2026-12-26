using System.IO;
using System.Windows.Input;

namespace TransparentTwitchChatWPF.Tests;

[TestClass]
public class LoadingSettingsTests
{
    [TestMethod]
    public void FreshInstallGetsTheDefaults()
    {
        using var folder = new SettingsFolder();
        AppSettings settings = folder.Open();

        Assert.AreEqual((int)ChatTypes.NativeChat, settings.GeneralSettings.ChatType);
        Assert.AreEqual(1.0, settings.GeneralSettings.ZoomLevel);
        Assert.IsTrue(settings.GeneralSettings.CheckForUpdates);
        Assert.AreEqual(AppSettings.CurrentSettingsVersion, settings.GeneralSettings.SettingsVersion);
        Assert.IsFalse(File.Exists(Path.Combine(folder.Folder, "AppSettings.damaged.json")));
    }

    // Values as v1.1.7 wrote them, including its chat type numbers and no jChatSettings.
    [TestMethod]
    [DataRow(0, ChatTypes.NativeChat)]   // KapChat
    [DataRow(1, ChatTypes.TwitchPopout)]
    [DataRow(2, ChatTypes.CustomURL)]
    [DataRow(3, ChatTypes.NativeChat)]   // jCyan
    public void UpgradesFromV117(int oldChatType, ChatTypes expected)
    {
        using var folder = new SettingsFolder();
        folder.WriteSettings($$"""
        {
          "CustomWindows": [ "https://example.com/widget" ],
          "Username": "somebody",
          "FadeChat": true,
          "FadeTime": "45",
          "BlockBotActivity": false,
          "ChatNotificationSound": "Alert 1.wav",
          "ThemeIndex": 4,
          "CustomCSS": "p { color: red; }",
          "TwitchPopoutCSS": "b { color: blue; }",
          "UseDefaultTwitchPopoutCSS": false,
          "ChatType": {{oldChatType}},
          "CustomURL": "https://example.com/chat",
          "ZoomLevel": 1.35,
          "OpacityLevel": 77,
          "AutoHideBorders": true,
          "EnableTrayIcon": false,
          "ConfirmClose": false,
          "HideTaskbarIcon": true,
          "AllowInteraction": false,
          "VersionTracker": 0.96,
          "HighlightUsersChat": true,
          "AllowedUsersList": [ "Friend" ],
          "BlockedUsersList": [ "Troll", "SpamBot" ],
          "ChannelID": "123",
          "OAuthToken": "not-a-real-token",
          "ChatHighlightColor": "#64102030",
          "OutputVolume": 0.4,
          "DeviceName": "Speakers",
          "DeviceID": 2,
          "ToggleBordersHotkey": { "Key": 94, "Modifiers": 6 },
          "BringToTopHotkey": null,
          "AllowMultipleInstances": true
        }
        """);

        AppSettings settings = folder.Open();
        GeneralSettings general = settings.GeneralSettings;

        Assert.AreEqual((int)expected, general.ChatType);
        Assert.AreEqual("https://example.com/widget", general.CustomWindows.Joined());
        Assert.AreEqual("somebody", general.Username);
        Assert.AreEqual("45", general.FadeTime);
        Assert.IsFalse(general.BlockBotActivity);
        Assert.AreEqual("p { color: red; }", general.CustomCSS);
        Assert.AreEqual("https://example.com/chat", general.CustomURL);
        Assert.AreEqual(1.35, general.ZoomLevel);
        Assert.AreEqual((byte)77, general.OpacityLevel);
        Assert.IsTrue(general.AutoHideBorders);
        Assert.IsFalse(general.EnableTrayIcon);
        Assert.IsFalse(general.ConfirmClose);
        Assert.AreEqual("Troll,SpamBot", general.BlockedUsersList.Joined());
        Assert.AreEqual("troll,spambot", settings.jChatSettings.BlockedUsers);
        Assert.AreEqual("not-a-real-token", general.OAuthToken);
        Assert.AreEqual(System.Windows.Media.Color.FromArgb(100, 16, 32, 48), general.ChatHighlightColor);
        Assert.AreEqual(Key.F5, general.ToggleBordersHotkey.Key);
        Assert.AreEqual(ModifierKeys.Control | ModifierKeys.Shift, general.ToggleBordersHotkey.Modifiers);
        Assert.IsNull(general.BringToTopHotkey);
        Assert.AreEqual(Key.F7, general.ToggleInteractableHotkey.Key, "a hotkey that isn't in the file keeps its default");

        // Starting again must not convert the chat type a second time.
        Assert.AreEqual((int)expected, folder.Open().GeneralSettings.ChatType);
    }

    [TestMethod]
    public void CurrentSettingsKeepTheirChatType()
    {
        using var folder = new SettingsFolder();
        folder.WriteSettings(
            """{ "ChatType": 3, "SettingsVersion": 1, "NativeChatVersion": "1.0.8", "CustomURL": "https://example.com" }""",
            """{ "Channel": "somebody", "Size": 3, "Regex": "spoiler" }""");

        AppSettings settings = folder.Open();

        Assert.AreEqual((int)ChatTypes.CustomURL, settings.GeneralSettings.ChatType);
        Assert.AreEqual("somebody", settings.jChatSettings.Channel);
        Assert.AreEqual(3, settings.jChatSettings.Size);
        Assert.AreEqual("spoiler", settings.jChatSettings.Regex);
        Assert.AreEqual(AppSettings.CurrentSettingsVersion, settings.GeneralSettings.SettingsVersion);
    }

    [TestMethod]
    public void PartialFileKeepsItsValuesAndDefaultsTheRest()
    {
        using var folder = new SettingsFolder();
        folder.WriteSettings("""{ "Username": "somebody", "FadeTime": null, "AllowedUsersList": null, "SettingsVersion": 2, "SomethingUnknown": 5 }""", "null");

        AppSettings settings = folder.Open();

        Assert.AreEqual("somebody", settings.GeneralSettings.Username);
        Assert.AreEqual("120", settings.GeneralSettings.FadeTime);
        Assert.AreEqual(0, settings.GeneralSettings.AllowedUsersList.Count);
        Assert.IsNotNull(settings.jChatSettings);
        Assert.AreEqual(1.0f, settings.GeneralSettings.OutputVolume);
    }

    [TestMethod]
    [DataRow("""[ { "Name": "GeneralSettings", "Value": { "Username": "some""")]
    [DataRow("not json at all")]
    [DataRow("{ }")]
    public void UnreadableFileIsKeptAsACopy(string contents)
    {
        using var folder = new SettingsFolder();
        folder.WriteFile(contents);

        AppSettings settings = folder.Open();

        Assert.AreEqual(string.Empty, settings.GeneralSettings.Username);
        Assert.AreEqual(contents, File.ReadAllText(Path.Combine(folder.Folder, "AppSettings.damaged.json")));
        Assert.AreEqual((int)ChatTypes.NativeChat, folder.Open().GeneralSettings.ChatType, "the replacement file has to load");
    }

    [TestMethod]
    public void OneBadValueDoesNotLoseTheFile()
    {
        using var folder = new SettingsFolder();
        folder.WriteSettings("""{ "Username": "somebody", "ThemeIndex": "abc" }""");

        folder.Open();

        StringAssert.Contains(File.ReadAllText(Path.Combine(folder.Folder, "AppSettings.damaged.json")), "somebody");
    }

    [TestMethod]
    public void ImportsTheOldestFormat()
    {
        using var folder = new SettingsFolder();
        folder.WriteFile("""[ { "Name": "Username", "Value": "somebody" }, { "Name": "ChatType", "Value": 1 }, { "Name": "BlockedUsersList", "Value": [ "Troll" ] } ]""",
            "GeneralSettings_MainWindow.json");

        AppSettings settings = folder.Open();

        Assert.AreEqual("somebody", settings.GeneralSettings.Username);
        Assert.AreEqual((int)ChatTypes.TwitchPopout, settings.GeneralSettings.ChatType);
        Assert.AreEqual("troll", settings.jChatSettings.BlockedUsers);
    }

    [TestMethod]
    [DataRow(false, false, "from104")] // only v1.0.4
    [DataRow(true, false, "from104")]  // v1.0.3 or older, then v1.0.4
    [DataRow(true, true, "older")]     // the other folder was used last
    public void ImportsFromTheFolderOfV104(bool hasOlder, bool olderIsNewest, string expected)
    {
        using var folder = new SettingsFolder();
        using var v104 = new SettingsFolder();
        const string name = "GeneralSettings_MainWindow.json";
        v104.WriteFile("""[ { "Name": "Username", "Value": "from104" }, { "Name": "ChatType", "Value": 2 } ]""", name);
        if (hasOlder)
        {
            folder.WriteFile("""[ { "Name": "Username", "Value": "older" }, { "Name": "ChatType", "Value": 2 } ]""", name);
            File.SetLastWriteTimeUtc(Path.Combine(folder.Folder, name), DateTime.UtcNow.AddDays(olderIsNewest ? 1 : -1));
        }

        AppSettings settings = Open();

        Assert.AreEqual(expected, settings.GeneralSettings.Username);
        Assert.AreEqual((int)ChatTypes.CustomURL, settings.GeneralSettings.ChatType);

        // Imported once. After that, the app's own file counts.
        settings.GeneralSettings.Username = "changed";
        settings.Persist();
        Assert.AreEqual("changed", Open().GeneralSettings.Username);

        AppSettings Open()
        {
            var opened = new AppSettings(folder.Folder, importOldFormat: true, v104.Folder);
            opened.Load();
            return opened;
        }
    }
}
