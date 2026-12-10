using System.ComponentModel;
using System.Windows.Media;

namespace TransparentTwitchChatWPF.Chats;

internal sealed class MultichatStatus : INotifyPropertyChanged
{
    public sealed record Indicator(string Label, Brush Color);

    private static readonly Indicator Waiting = new("Waiting for channel", Brushes.LightGray);
    public Indicator Twitch { get; private set; } = Waiting;
    public Indicator Kick { get; private set; } = Waiting;

    public event PropertyChangedEventHandler PropertyChanged;

    public void Set(string platform, string state)
    {
        var indicator = state switch
        {
            "connected" => new Indicator("Connected", Brushes.LightGreen),
            "connecting" => new Indicator("Connecting…", Brushes.Khaki),
            "reconnecting" => new Indicator("Reconnecting…", Brushes.Khaki),
            "error" => new Indicator("Unavailable", Brushes.LightCoral),
            "disabled" => new Indicator("Disabled", Brushes.LightGray),
            "waiting" => Waiting,
            _ => null
        };

        if (indicator == null) return;
        if (platform == "Twitch" && indicator != Twitch)
        {
            Twitch = indicator;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Twitch)));
        }
        else if (platform == "Kick" && indicator != Kick)
        {
            Kick = indicator;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Kick)));
        }
    }
}
