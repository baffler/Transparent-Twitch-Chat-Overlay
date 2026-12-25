namespace TransparentTwitchChatWPF.Tests;

[TestClass]
public class BlockedPeopleTests
{
    [TestMethod]
    public void MergesBothListsWithoutLosingAName()
    {
        using var folder = new SettingsFolder();
        folder.WriteSettings(
            """{ "BlockedUsersList": [ "Troll", " spaced ", "one,two", "" ], "SettingsVersion": 1, "NativeChatVersion": "1.0.8" }""",
            """{ "BlockedUsers": "troll,SPAMBOT,,extra" }""");

        AppSettings settings = folder.Open();

        Assert.AreEqual("Troll,spaced,one,two,SPAMBOT,extra", settings.GeneralSettings.BlockedUsersList.Joined());
        Assert.AreEqual("troll,spaced,one,two,spambot,extra", settings.jChatSettings.BlockedUsers);
    }

    [TestMethod]
    public void MergesOnlyOnce()
    {
        using var folder = new SettingsFolder();
        folder.WriteSettings("""{ "BlockedUsersList": [ "a" ], "SettingsVersion": 1 }""", """{ "BlockedUsers": "b" }""");
        folder.EditAndRestart(draft => draft.BlockedPeople.Remove("b"));

        AppSettings settings = folder.Open();

        Assert.AreEqual("a", settings.GeneralSettings.BlockedUsersList.Joined());
        Assert.AreEqual("a", settings.jChatSettings.BlockedUsers);
    }

    [TestMethod]
    public void EditingWritesBothPlaces()
    {
        using var folder = new SettingsFolder();
        AppSettings settings = folder.EditAndRestart(draft => draft.BlockedPeople.Add("NewTroll"));

        Assert.AreEqual("NewTroll", settings.GeneralSettings.BlockedUsersList.Joined());
        Assert.AreEqual("newtroll", settings.jChatSettings.BlockedUsers);
        CollectionAssert.AreEqual(new[] { "newtroll" }, settings.jChatSettings.BlockList);
    }

    // Someone goes back to 1.2.0, which edits the two lists separately, and then upgrades again.
    [TestMethod]
    public void ShowsNamesAnOlderVersionAddedToJustOneList()
    {
        using var folder = new SettingsFolder();
        folder.WriteSettings("""{ "BlockedUsersList": [ "a" ], "SettingsVersion": 2 }""", """{ "BlockedUsers": "a,b" }""");

        var draft = new View.Settings.SettingsDraft(folder.Open());

        CollectionAssert.AreEqual(new[] { "a", "b" }, draft.BlockedPeople);
    }
}
