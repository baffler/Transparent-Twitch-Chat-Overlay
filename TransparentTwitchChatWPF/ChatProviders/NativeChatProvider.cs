using Microsoft.Web.WebView2.Core;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using TransparentTwitchChatWPF.Helpers;
using TransparentTwitchChatWPF.Properties;
using TransparentTwitchChatWPF.Twitch;

namespace TransparentTwitchChatWPF.ChatProviders;

public class NativeChatProvider : IChatProvider
{
    public Uri GetNavigationUri()
    {
        string hostName = OverlayPathHelper.GetNativeChatHostname();
        return new Uri($"https://{hostName}/v2/index.html");
    }

    public Task ConfigureAsync(CoreWebView2 coreWebView2)
    {
        // PostWebMessageAsJson delivers to whatever document is loaded,
        // so never send config unless it's NativeChat itself.
        if (!OverlayPathHelper.IsNativeChatUri(coreWebView2.Source))
            return Task.CompletedTask;

        SyncChannelSettings();

        PostWebMessage(coreWebView2, "config", App.Settings.jChatSettings);

        return Task.CompletedTask;
    }

    // --- Helper methods --------------------------
    private void SyncChannelSettings()
    {
        if (App.Settings?.jChatSettings == null || App.Settings?.GeneralSettings == null)
        {
            // Settings failed to load — bail out gracefully or initialize defaults
            throw new InvalidOperationException(
                "App.Settings or its sub-settings are null. Settings may have failed to load from disk.");
        }

        if (string.IsNullOrEmpty(App.Settings.jChatSettings.Channel))
        {
            App.Settings.jChatSettings.Channel = !string.IsNullOrEmpty(App.Settings.GeneralSettings.Username)
                ? App.Settings.GeneralSettings.Username
                : string.Empty;
        }

        App.Settings.SyncJChatSettings();
    }

    /// <summary>
    /// Shows a host-originated line (redemption, warning) in NativeChat.
    /// The client renders it as text. Older clients ignore unknown message types.
    /// </summary>
    public static void PostHostMessage(CoreWebView2 coreWebView2, string text, string nick = "", string color = "")
    {
        if (coreWebView2 == null || !OverlayPathHelper.IsNativeChatUri(coreWebView2.Source))
            return;

        PostWebMessage(coreWebView2, "hostMessage", new { Text = text, Nick = nick, Color = color });
    }

    /// <summary>
    /// Answers a "twitchApi" request from NativeChat. The page gets the result, never the token.
    /// </summary>
    public static async Task HandleTwitchApiRequestAsync(CoreWebView2 coreWebView2, JsonElement request)
    {
        if (!request.TryGetProperty("id", out JsonElement idElement) ||
            idElement.ValueKind != JsonValueKind.Number ||
            !idElement.TryGetInt32(out int id))
        {
            return;
        }

        string path = request.TryGetProperty("path", out JsonElement pathElement) &&
                      pathElement.ValueKind == JsonValueKind.String
            ? pathElement.GetString()
            : null;

        string token = App.Settings.GeneralSettings.OAuthToken;
        JsonElement? data = await NativeChatTwitchApi.GetAsync(path, token);

        // The view may have moved to another page while Twitch was answering.
        if (!OverlayPathHelper.IsNativeChatUri(coreWebView2.Source))
            return;

        PostWebMessage(coreWebView2, "twitchApiResult", new
        {
            Id = id,
            Ok = data.HasValue,
            SignedIn = !string.IsNullOrEmpty(token),
            Data = data
        });
    }

    private static void PostWebMessage(CoreWebView2 coreWebView2, string type, object payload)
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        var message = new { Type = type, Payload = payload };
        coreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(message, options));
    }
}
