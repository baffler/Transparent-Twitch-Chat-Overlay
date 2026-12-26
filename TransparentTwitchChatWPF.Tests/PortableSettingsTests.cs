using System.IO;
using TransparentTwitchChatWPF.Helpers;

namespace TransparentTwitchChatWPF.Tests;

[TestClass]
public class PortableSettingsTests
{
    private readonly string _root = Directory.CreateTempSubdirectory("ttco-portable-test-").FullName;

    private string Current => Path.Combine(_root, "current");
    private string Temp => Path.Combine(_root, "packages", "VelopackTemp");
    private string Settings => Path.Combine(_root, "settings");

    [TestCleanup]
    public void DeleteFolder() => Directory.Delete(_root, recursive: true);

    private static string Write(string folder, string name, string text, int minutesAgo = 0)
    {
        string file = Path.Combine(folder, "settings", name);
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        File.WriteAllText(file, text);
        File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddMinutes(-minutesAgo));
        return file;
    }

    private string Read(string name) => File.ReadAllText(Path.Combine(Settings, name));

    [TestMethod]
    public void AnUpdateKeepsEveryFileFromTheReplacedVersion()
    {
        string old = Path.Combine(Temp, "tmp_old");
        Write(old, "AppSettings.json", "main");
        Write(old, "MainWindow_State.json", "window");
        Write(old, "-12345.json", "widget");
        Write(old, "sub/own.txt", "own");

        PortableSettings.RescueFromReplacedVersion(_root, Temp);

        Assert.AreEqual("main", Read("AppSettings.json"));
        Assert.AreEqual("window", Read("MainWindow_State.json"));
        Assert.AreEqual("widget", Read("-12345.json"));
        Assert.AreEqual("own", Read("sub/own.txt"));
        Assert.HasCount(4, Directory.GetFiles(Settings, "*", SearchOption.AllDirectories));
        Assert.AreEqual(Settings, PortableSettings.FindFolder(_root, Current));
    }

    [TestMethod]
    public void AnUpdateNeverReplacesSettingsInTheNewPlace()
    {
        Write(_root, "AppSettings.json", "mine", minutesAgo: 60);
        Write(Path.Combine(Temp, "tmp_old"), "AppSettings.json", "other");
        Write(Current, "AppSettings.json", "other");

        PortableSettings.RescueFromReplacedVersion(_root, Temp);

        Assert.AreEqual(Settings, PortableSettings.FindFolder(_root, Current));
        Assert.AreEqual("mine", Read("AppSettings.json"));
    }

    [TestMethod]
    public void AnUpdateTakesTheNewestSettingsIfAFailedOneLeftSomeBehind()
    {
        Write(Path.Combine(Temp, "tmp_a"), "AppSettings.json", "failed update", minutesAgo: 600);
        Write(Path.Combine(Temp, "tmp_b"), "AppSettings.json", "latest", minutesAgo: 5);
        Write(Path.Combine(Temp, "tmp_c"), "MainWindow_State.json", "no main file");
        Directory.CreateDirectory(Path.Combine(Temp, "tmp_d"));

        PortableSettings.RescueFromReplacedVersion(_root, Temp);

        Assert.AreEqual("latest", Read("AppSettings.json"));
        Assert.IsFalse(File.Exists(Path.Combine(Settings, "MainWindow_State.json")));
    }

    [TestMethod]
    public void AnUpdateFillsASettingsFolderThatHasNoMainFile()
    {
        Write(_root, "AppSettings.json.tmp", "cut off");
        Write(_root, "notes.txt", "keep");
        Write(Path.Combine(Temp, "tmp_old"), "AppSettings.json", "main");

        PortableSettings.RescueFromReplacedVersion(_root, Temp);

        Assert.AreEqual("main", Read("AppSettings.json"));
        Assert.AreEqual("keep", Read("notes.txt"));
    }

    [TestMethod]
    public void AnUpdateWithNothingToKeepDoesNothing()
    {
        PortableSettings.RescueFromReplacedVersion(_root, Temp);
        Directory.CreateDirectory(Path.Combine(Temp, "tmp_old"));
        PortableSettings.RescueFromReplacedVersion(_root, Temp);

        Assert.IsFalse(Directory.Exists(Settings));
    }

    [TestMethod]
    public void AFreshCopyUsesTheNewPlace()
    {
        Assert.AreEqual(Settings, PortableSettings.FindFolder(_root, Current));
        Assert.IsFalse(Directory.Exists(Settings));
    }

    [TestMethod]
    public void ExtractingOverAnOlderVersionKeepsItsSettings()
    {
        string old = Write(Current, "AppSettings.json", "main");
        Write(Current, "MainWindow_State.json", "window");

        Assert.AreEqual(Settings, PortableSettings.FindFolder(_root, Current));
        Assert.AreEqual("main", Read("AppSettings.json"));
        Assert.AreEqual("window", Read("MainWindow_State.json"));
        Assert.IsTrue(File.Exists(old), "The old settings stay, in case someone goes back.");
    }

    [TestMethod]
    [DataRow("AppSettings.json")]
    [DataRow("MainWindow_State.json")]
    public void SettingsThatCannotBeCopiedAreUsedWhereTheyAre(string lockedFile)
    {
        Write(Current, "AppSettings.json", "main");
        Write(Current, "MainWindow_State.json", "window");

        using (File.Open(Path.Combine(Current, "settings", lockedFile), FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.AreEqual(Path.Combine(Current, "settings"), PortableSettings.FindFolder(_root, Current));

        Assert.IsFalse(File.Exists(Path.Combine(Settings, "AppSettings.json")));

        Assert.AreEqual(Settings, PortableSettings.FindFolder(_root, Current));
        Assert.AreEqual("main", Read("AppSettings.json"));
        Assert.AreEqual("window", Read("MainWindow_State.json"));
    }

    [TestMethod]
    public void AFileThatIsLockedForAMomentIsStillKept()
    {
        string file = Write(Path.Combine(Temp, "tmp_old"), "AppSettings.json", "main");
        FileStream scanner = File.Open(file, FileMode.Open, FileAccess.Read, FileShare.None);
        Task release = Task.Delay(400).ContinueWith(_ => scanner.Dispose());

        PortableSettings.RescueFromReplacedVersion(_root, Temp);
        release.Wait();

        Assert.AreEqual("main", Read("AppSettings.json"));
    }
}
