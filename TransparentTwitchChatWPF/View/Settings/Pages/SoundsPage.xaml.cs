using Microsoft.Win32;
using NAudio.Wave;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace TransparentTwitchChatWPF.View.Settings;

/// <summary>
/// The sound for new chat messages.
/// </summary>
public partial class SoundsPage : UserControl
{
    private const string NoSound = "None";
    private const string DefaultFolder = "Default";

    private record SoundChoice(string File, string Label);
    private record DeviceChoice(int Id, string Name, string Label);

    private readonly SettingsDraft _draft;
    private WaveOutEvent _player;
    private bool _isFilling;

    public SoundsPage(SettingsDraft draft)
    {
        InitializeComponent();
        DataContext = _draft = draft;
        ShowDevices();
        ShowFolder();
    }

    public void Close()
    {
        StopPlaying();
    }

    private string FolderPath => _draft.SoundFolder == DefaultFolder || !Directory.Exists(_draft.SoundFolder)
        ? Path.Combine(AppContext.BaseDirectory, "assets")
        : _draft.SoundFolder;

    private void ShowFolder()
    {
        bool isDefault = _draft.SoundFolder == DefaultFolder;
        FolderRow.Note = isDefault ? "The sounds that come with the app." : _draft.SoundFolder;
        FolderRow.Error = isDefault || Directory.Exists(_draft.SoundFolder)
            ? string.Empty
            : "This folder is gone. The sounds that come with the app are used until it's back.";
        DefaultFolderButton.IsEnabled = !isDefault;

        var sounds = new List<SoundChoice> { new(NoSound, NoSound) };
        try
        {
            sounds.AddRange(new[] { "*.wav", "*.mp3" }
                .SelectMany(type => Directory.GetFiles(FolderPath, type))
                .Select(Path.GetFileName)
                .Select(name => new SoundChoice(name, Path.GetFileNameWithoutExtension(name))));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            FolderRow.Error = "This folder can't be read.";
        }

        // Keep the saved sound even if its file is missing, instead of quietly turning the sound off.
        SoundChoice selected = sounds.Find(sound => string.Equals(sound.File, _draft.Sound, StringComparison.OrdinalIgnoreCase));
        if (selected == null)
            sounds.Add(selected = new SoundChoice(_draft.Sound, $"{_draft.Sound} (not in this folder)"));

        Fill(SoundBox, sounds, selected);
        ShowPlayButton();
    }

    private void ShowDevices()
    {
        var devices = new List<DeviceChoice> { new(-1, DefaultFolder, "Default") };
        try
        {
            for (int id = 0; id < WaveOut.DeviceCount; id++)
            {
                string name = WaveOut.GetCapabilities(id).ProductName;
                devices.Add(new DeviceChoice(id, name, name));
            }
        }
        catch (NAudio.MmException ex)
        {
            // A device was unplugged while listing them.
            Debug.WriteLine($"Could not list every sound device: {ex.Message}");
        }

        DeviceChoice selected = devices[0];
        if (_draft.SoundDeviceId >= 0)
        {
            // Windows renumbers devices when one is plugged in or removed, so the name counts most.
            selected = devices.Find(device => device.Id == _draft.SoundDeviceId && device.Name == _draft.SoundDeviceName)
                ?? devices.Find(device => device.Id >= 0 && device.Name == _draft.SoundDeviceName);

            if (selected == null)
                devices.Add(selected = new DeviceChoice(_draft.SoundDeviceId, _draft.SoundDeviceName, $"{_draft.SoundDeviceName} (not connected)"));
            else
                _draft.SoundDeviceId = selected.Id;
        }

        Fill(DeviceBox, devices, selected);
    }

    // Refilling a list clears its selection for a moment, which must not end up in the draft.
    private void Fill<T>(ComboBox box, List<T> items, T selected)
    {
        _isFilling = true;
        box.ItemsSource = items;
        box.SelectedItem = selected;
        _isFilling = false;
    }

    private void ShowPlayButton()
    {
        PlayButton.IsEnabled = _draft.Sound != NoSound;
        SoundRow.Error = string.Empty;
    }

    private void SoundBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isFilling || SoundBox.SelectedItem is not SoundChoice sound) return;
        _draft.Sound = sound.File;
        ShowPlayButton();
    }

    private void DeviceBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isFilling || DeviceBox.SelectedItem is not DeviceChoice device) return;
        _draft.SoundDeviceId = device.Id;
        _draft.SoundDeviceName = device.Name;
    }

    private void ChangeFolder_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "Pick a folder with .wav or .mp3 files" };
        if (Directory.Exists(_draft.SoundFolder))
            dialog.InitialDirectory = _draft.SoundFolder;

        if (dialog.ShowDialog(Window.GetWindow(this)) == true)
        {
            _draft.SoundFolder = dialog.FolderName;
            ShowFolder();
        }
    }

    private void DefaultFolder_Click(object sender, RoutedEventArgs e)
    {
        _draft.SoundFolder = DefaultFolder;
        ShowFolder();
    }

    private void Play_Click(object sender, RoutedEventArgs e)
    {
        StopPlaying();
        SoundRow.Error = string.Empty;

        AudioFileReader file = null;
        var player = new WaveOutEvent { DeviceNumber = _draft.SoundDeviceId };
        try
        {
            file = new AudioFileReader(Path.Combine(FolderPath, _draft.Sound)) { Volume = _draft.VolumePercent / 100f };
            player.Init(file);
            player.PlaybackStopped += (_, _) =>
            {
                player.Dispose();
                file.Dispose();
                if (_player == player) _player = null;
            };
            player.Play();
            _player = player;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Could not play the sound: {ex.Message}");
            player.Dispose();
            file?.Dispose();
            SoundRow.Error = "This sound can't be played. Check the file and the output device.";
        }
    }

    private void StopPlaying()
    {
        _player?.Stop();
        _player = null;
    }
}
