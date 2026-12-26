using System.Text.Json;
using Microsoft.Web.WebView2.Core;

namespace TransparentTwitchChatWPF.ChatProviders;

public sealed class MultichatProvider : IChatProvider
{
    internal const string Hostname = "multichat.ttco.example";
    internal const string OverlayUrl = "https://" + Hostname + "/multichat.html";

    public Uri GetNavigationUri() => new(OverlayUrl);

    public async Task ConfigureAsync(CoreWebView2 coreWebView2)
    {
        var settings = App.Settings.GeneralSettings;
        var twitch = settings.MultichatTwitchEnabled ? settings.MultichatTwitchUsername : "";
        var kick = settings.MultichatKickEnabled ? settings.MultichatKickUsername : "";
        var fade = settings.FadeChat && int.TryParse(settings.FadeTime, out var seconds) &&
                   seconds is >= 1 and <= 86400 ? seconds : 0;
        var args = JsonSerializer.Serialize(new object[] { twitch, kick, fade,
            settings.MultichatTwitchEnabled, settings.MultichatKickEnabled });

        await coreWebView2.ExecuteScriptAsync($"window.multichat?.start(...{args})");
    }
}
