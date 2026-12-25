using System.Collections.Specialized;
using System.IO;
using TransparentTwitchChatWPF.View.Settings;

namespace TransparentTwitchChatWPF.Tests;

/// <summary>
/// A temporary settings folder, so the tests never touch the real one.
/// </summary>
public sealed class SettingsFolder : IDisposable
{
    public string Folder { get; } = Directory.CreateTempSubdirectory("ttco-settings-test-").FullName;
    public string File => Path.Combine(Folder, "AppSettings.json");

    /// <summary>Starts the app's settings from this folder, like a new launch does.</summary>
    public AppSettings Open()
    {
        var settings = new AppSettings(Folder, importOldFormat: true);
        settings.Load();
        return settings;
    }

    public void WriteFile(string json, string name = "AppSettings.json")
    {
        System.IO.File.WriteAllText(Path.Combine(Folder, name), json);
    }

    /// <summary>
    /// Writes AppSettings.json the way the app does. Pass null for nativeChat to leave it out, as v1.1.7 did.
    /// </summary>
    public void WriteSettings(string general, string nativeChat = null)
    {
        const string assembly = "TransparentTwitchChatWPF, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null";
        string items = $$"""{ "Type": "TransparentTwitchChatWPF.GeneralSettings, {{assembly}}", "Name": "GeneralSettings", "Value": {{general}} }""";
        if (nativeChat != null)
            items += $$""", { "Type": "TransparentTwitchChatWPF.jChatConfig, {{assembly}}", "Name": "jChatSettings", "Value": {{nativeChat}} }""";
        WriteFile("[" + items + "]");
    }

    /// <summary>Opens the settings window's draft, changes it, saves, and starts the settings again.</summary>
    public AppSettings EditAndRestart(Action<SettingsDraft> edit)
    {
        var draft = new SettingsDraft(Open());
        edit(draft);
        draft.Save();
        return Open();
    }

    public void Dispose()
    {
        Directory.Delete(Folder, recursive: true);
    }
}

public static class StringCollectionExtensions
{
    public static string Joined(this StringCollection names) => string.Join(",", names.Cast<string>());
}
