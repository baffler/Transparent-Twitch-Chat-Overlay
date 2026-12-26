using TransparentTwitchChatWPF.View;
using TransparentTwitchChatWPF.View.Settings;

namespace TransparentTwitchChatWPF.Tests;

[TestClass]
public class FirstSetupTests
{
    [TestMethod]
    public void FreshInstallNeedsSetup()
    {
        using var folder = new SettingsFolder();
        AppSettings settings = folder.Open();

        Assert.IsFalse(settings.IsChatSetUp);
        Assert.IsFalse(settings.GeneralSettings.ShowTips);
    }

    [TestMethod]
    [DataRow(ChatTypes.NativeChat, "", "", "", false)]
    [DataRow(ChatTypes.NativeChat, "", "nativename", "", true)]
    [DataRow(ChatTypes.NativeChat, "somebody", "", "", true)]    // NativeChat falls back to this one
    [DataRow(ChatTypes.NativeChat, "", "", "https://example.com", false)]
    [DataRow(ChatTypes.TwitchPopout, "", "nativename", "", false)]
    [DataRow(ChatTypes.TwitchPopout, "somebody", "", "", true)]
    [DataRow(ChatTypes.KapChat, " ", "", "", false)]
    [DataRow(ChatTypes.KapChat, "somebody", "", "", true)]
    [DataRow(ChatTypes.CustomURL, "somebody", "nativename", "", false)]
    [DataRow(ChatTypes.CustomURL, "", "", "https://example.com", true)]
    public void KnowsIfThereIsAChatToShow(ChatTypes type, string username, string nativeChannel, string customUrl, bool expected)
    {
        using var folder = new SettingsFolder();
        folder.WriteSettings(
            $$"""{ "ChatType": {{(int)type}}, "SettingsVersion": 2, "Username": "{{username}}", "CustomURL": "{{customUrl}}" }""",
            $$"""{ "Channel": "{{nativeChannel}}" }""");

        Assert.AreEqual(expected, folder.Open().IsChatSetUp);
    }

    // People updating from v1.1.7 already know the app, so they shouldn't get the setup or the tips.
    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    public void ExistingUsersSkipSetupAndTips(int oldChatType)
    {
        using var folder = new SettingsFolder();
        folder.WriteSettings($$"""{ "ChatType": {{oldChatType}}, "Username": "somebody", "CustomURL": "https://example.com/chat" }""");
        AppSettings settings = folder.Open();

        Assert.IsTrue(settings.IsChatSetUp);
        Assert.IsFalse(settings.GeneralSettings.ShowTips);
    }

    [TestMethod]
    [DataRow(ChatTypes.NativeChat, ChatTypes.NativeChat)]
    [DataRow(ChatTypes.TwitchPopout, ChatTypes.TwitchPopout)]
    [DataRow(ChatTypes.KapChat, ChatTypes.KapChat)]
    [DataRow(ChatTypes.CustomURL, ChatTypes.NativeChat)] // it can't show a channel
    public void EnteringAChannelFinishesSetup(ChatTypes before, ChatTypes after)
    {
        using var folder = new SettingsFolder();
        folder.WriteSettings($$"""{ "ChatType": {{(int)before}}, "SettingsVersion": 2 }""");

        SettingsDraft.SaveChannel(folder.Open(), "somebody");
        AppSettings settings = folder.Open();

        Assert.IsTrue(settings.IsChatSetUp);
        Assert.AreEqual((int)after, settings.GeneralSettings.ChatType);
        Assert.AreEqual("somebody", after == ChatTypes.NativeChat ? settings.jChatSettings.Channel : settings.GeneralSettings.Username);
    }

    [TestMethod]
    [DataRow("somebody", true)]
    [DataRow("Some_Body1", true)]
    [DataRow("@somebody", true)]
    [DataRow("https://www.twitch.tv/somebody", true)]
    [DataRow("", false)]
    [DataRow("   ", false)]
    [DataRow("some body", false)]
    [DataRow("somebody!", false)]
    [DataRow("abcdefghijklmnopqrstuvwxyz", false)] // Twitch allows 25 characters
    public void ChecksTheChannelName(string typed, bool isUsable)
    {
        string problem = SetupPanel.FindChannelProblem(SettingsDraft.CleanChannel(typed));

        Assert.AreEqual(isUsable, problem == null, problem);
    }
}
