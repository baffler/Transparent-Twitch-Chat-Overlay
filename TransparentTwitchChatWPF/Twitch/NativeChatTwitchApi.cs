using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace TransparentTwitchChatWPF.Twitch;

/// <summary>
/// Makes Twitch API calls for the NativeChat page, so the OAuth token never leaves the app.
/// Only the read-only lookups NativeChat needs are allowed.
/// </summary>
public static class NativeChatTwitchApi
{
    private const string ClientId = "yv4bdnndvd4gwsfw7jnfixp0mnofn7";

    private static readonly Regex AllowedPaths = new(
        @"\A/(?:" +
        @"users\?(?:login=[A-Za-z0-9_]{1,25}|id=[0-9]{1,20})" +
        @"|chat/color\?user_id=[0-9]{1,20}" +
        @"|chat/badges/global" +
        @"|chat/badges\?broadcaster_id=[0-9]{1,20}" +
        @"|bits/cheermotes\?broadcaster_id=[0-9]{1,20}" +
        @")\z",
        RegexOptions.CultureInvariant);

    private static readonly HttpClient Http = new(new HttpClientHandler { AllowAutoRedirect = false })
    {
        Timeout = TimeSpan.FromSeconds(10)
    };

    public static bool IsAllowedPath(string path)
    {
        return path != null && AllowedPaths.IsMatch(path);
    }

    /// <summary>
    /// Returns the JSON Twitch sent back, or null if the path isn't allowed, there is
    /// no token, or the request failed. NativeChat has its own fallbacks for that.
    /// </summary>
    public static async Task<JsonElement?> GetAsync(string path, string token)
    {
        if (!IsAllowedPath(path) || string.IsNullOrEmpty(token))
            return null;

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "https://api.twitch.tv/helix" + path);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            request.Headers.Add("Client-Id", ClientId);

            using HttpResponseMessage response = await Http.SendAsync(request).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
                return null;

            using JsonDocument document = JsonDocument.Parse(await response.Content.ReadAsStringAsync().ConfigureAwait(false));
            return document.RootElement.Clone();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or FormatException)
        {
            return null;
        }
    }
}
