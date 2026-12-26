using System.Diagnostics;
using TwitchLib.Api;

namespace TransparentTwitchChatWPF.Twitch;

public enum TwitchAccountState
{
    NotConnected,
    Connecting,
    Checking,
    Connected,
    Expired,
    CouldNotCheck
}

/// <summary>
/// The Twitch login shown in the settings window. Connecting and disconnecting is saved right away, not when the
/// window is saved. This lives as long as the app, so a login that finishes after the window was closed still counts.
/// </summary>
public class TwitchAccount
{
    private readonly ITwitchAuthService _authService;
    private readonly TwitchService _twitchService;
    private readonly TwitchAPI _api = new();
    private bool _gotLogin;

    public event Action Changed;

    public TwitchAccountState State { get; private set; }
    public string Status { get; private set; } = string.Empty;

    public TwitchAccount(ITwitchAuthService authService, TwitchService twitchService)
    {
        _authService = authService;
        _twitchService = twitchService;
        _authService.AccessTokenReceived += (_, token) =>
        {
            _gotLogin = true;
            _ = UseLoginAsync(token);
        };
        SetState(TwitchAccountState.NotConnected, "Not connected");
    }

    /// <summary>Asks Twitch if the saved login still works.</summary>
    public async Task CheckAsync()
    {
        if (State == TwitchAccountState.Connecting) return;

        string token = App.Settings.GeneralSettings.OAuthToken;
        if (string.IsNullOrEmpty(token))
        {
            SetState(TwitchAccountState.NotConnected, "Not connected");
            return;
        }

        SetState(TwitchAccountState.Checking, "Checking...");

        try
        {
            var login = await _api.Auth.ValidateAccessTokenAsync(token);

            // Connected or disconnected in the meantime, which already shows its own status.
            if (token != App.Settings.GeneralSettings.OAuthToken) return;

            if (login == null)
            {
                SetState(TwitchAccountState.Expired, "The login has expired. Connect again to renew it.");
                return;
            }

            if (App.Settings.GeneralSettings.ChannelID != login.UserId)
            {
                App.Settings.GeneralSettings.ChannelID = login.UserId;
                App.Settings.Persist();
            }

            int days = TimeSpan.FromSeconds(login.ExpiresIn).Days;
            string renewal = days == 0 ? "today" : days == 1 ? "within 1 day" : $"within {days} days";
            SetState(TwitchAccountState.Connected, $"Connected as {login.Login}. Renew the login {renewal}.");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Could not check the Twitch login: {ex.GetType().Name}");
            if (token == App.Settings.GeneralSettings.OAuthToken)
                SetState(TwitchAccountState.CouldNotCheck, "Couldn't reach Twitch to check the login.");
        }
    }

    /// <summary>Opens the browser and waits until the user approves the login, for up to two minutes.</summary>
    public async Task ConnectAsync()
    {
        if (State == TwitchAccountState.Connecting) return;

        _gotLogin = false;
        SetState(TwitchAccountState.Connecting, "Waiting for you to approve the login in your browser...");
        await _authService.ConnectAsync();
        if (_gotLogin) return;

        SetState(TwitchAccountState.NotConnected, "The login wasn't finished. Try again.");
        if (!string.IsNullOrEmpty(App.Settings.GeneralSettings.OAuthToken))
            await CheckAsync(); // The earlier login is still there.
    }

    public async Task DisconnectAsync()
    {
        await ForgetLoginAsync();
        SetState(TwitchAccountState.NotConnected, "Not connected");
    }

    private async Task UseLoginAsync(string token)
    {
        // Redemptions stay on the login they were started with, so stop them before switching.
        await ForgetLoginAsync();

        App.Settings.GeneralSettings.OAuthToken = token;
        App.Settings.Persist();

        SetState(TwitchAccountState.Checking, "Checking...");
        await CheckAsync();

        if (App.Settings.GeneralSettings.RedemptionsEnabled)
            await _twitchService.InitializeAsync();
    }

    private async Task ForgetLoginAsync()
    {
        try
        {
            await _twitchService.DisconnectTwitchConnectionAsync();
        }
        catch (Exception ex)
        {
            // Closing the redemptions connection failed. The login still has to go.
            Debug.WriteLine($"Could not close the Twitch connection: {ex.GetType().Name}");
            App.Settings.GeneralSettings.ChannelID = string.Empty;
            App.Settings.GeneralSettings.OAuthToken = string.Empty;
            App.Settings.Persist();
        }
    }

    private void SetState(TwitchAccountState state, string status)
    {
        State = state;
        Status = status;
        Changed?.Invoke();
    }
}
