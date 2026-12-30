using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using TwitchLib.Api;
using TwitchLib.Api.Auth;
using TwitchLib.Api.Core.Enums;
using TwitchLib.Api.Core.Exceptions;
using TwitchLib.Api.Helix.Models.Users.GetUsers;
using TwitchLib.EventSub.Core.SubscriptionTypes.Channel;
using TwitchLib.EventSub.Websockets;
using TwitchLib.EventSub.Websockets.Client;
using TwitchLib.EventSub.Websockets.Core.EventArgs;
using TwitchLib.EventSub.Websockets.Core.EventArgs.Channel;
using TransparentTwitchChatWPF.Utils;
using TransparentTwitchChatWPF.Helpers;

namespace TransparentTwitchChatWPF.Twitch;

public class TwitchService : IHostedService, IDisposable
{
    // DI
    private readonly ILogger<TwitchService> _logger;

    private readonly TwitchAPI _api;
    private readonly EventSubWebsocketClient _eventSubWebsocketClient;
    private string _userId;

    public event EventHandler<AccessTokenValidatedEventArgs> AccessTokenValidated;
    public event EventHandler<TwitchUserDataEventArgs> UserDataFetched;

    public event EventHandler<ChannelPointsCustomRewardRedemptionArgs> ChannelPointsRewardRedeemed;

    public string AuthTokenExpiration { get; private set; } = "...";
    public string TwitchConnectionStatus { get; private set; } = "Not Connected";
    public BitmapImage ProfileImage { get; private set; }

    private bool _isEventSubInit = false;

    private readonly Random _random = new Random();

    private EventSubRetries _retries = new();
    private CancellationTokenSource _stopEventSub = new();
    private bool _toldUserItWorks;

    private bool _disposedValue; // To detect redundant calls

    public TwitchService(ILogger<TwitchService> logger,
        EventSubWebsocketClient eventSubWebsocketClient)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        _logger.LogInformation("TwitchService as IHostedService constructed!");

        _eventSubWebsocketClient = eventSubWebsocketClient ?? throw new ArgumentNullException(nameof(eventSubWebsocketClient));

        _api = new TwitchAPI();
        // Initialize Twitch API settings (Client ID and Access Token)
        _api.Settings.ClientId = "yv4bdnndvd4gwsfw7jnfixp0mnofn7";
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (!_isEventSubInit)
        {
            _logger.LogInformation("EventSub wasn't initialized yet, skipping StartAsync.");
            return;
        }

        _logger.LogInformation("Starting _eventSubWebsocketClient...");
        var token = App.Settings.GeneralSettings.OAuthToken;
        var userId = App.Settings.GeneralSettings.ChannelID;

        if (string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(userId))
        {
            _logger.LogWarning("Twitch credentials are not set in App.SettingsObject");
            return;
        }

        // Get Application Token with Client credentials grant flow.
        // https://dev.twitch.tv/docs/authentication/getting-tokens-oauth/#client-credentials-grant-flow
        _api.Settings.AccessToken = token;
        //_logger.LogInformation("_eventSubWebsocketClient AccessToken set to: " + token);

        _userId = userId;
        _logger.LogInformation("_eventSubWebsocketClient _userId set to: " + userId);

        CancellationToken stopped = _stopEventSub.Token;
        if (!await _eventSubWebsocketClient.ConnectAsync())
            await RetryAsync(stopped);
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Stopping _eventSubWebsocketClient...");
        _stopEventSub.Cancel();
        await _eventSubWebsocketClient.DisconnectAsync();
    }

    public async Task InitializeAsync()
    {
        _logger.LogInformation("InitializeAsync()");
        await ValidateTwitchConnectionAsync();
    }

    private async Task ValidateTwitchConnectionAsync()
    {
        var oAuth = App.Settings.GeneralSettings.OAuthToken;
        if (!string.IsNullOrEmpty(oAuth))
        {
            _api.Settings.AccessToken = oAuth;
            if (!await ValidateAuthTokenAsync(oAuth)) return;
            await FetchUserDataAsync();
            InitEventSub();
        }
    }

    private async Task FetchUserDataAsync()
    {
        try
        {
            var getUser = await _api.Helix.Users.GetUsersAsync();
            GetUsersResponseCallback(getUser);
        }
        catch (Exception e)
        {
            // Twitch already accepted the login, so this is only a hiccup. The channel ID is saved from last time.
            _logger.LogWarning($"Could not get the Twitch user: {e.GetType().Name}");
        }
    }

    private void GetUsersResponseCallback(GetUsersResponse e)
    {
        _logger.LogInformation("GetUsersResponseCallback");

        string userName = e.Users[0].DisplayName;
        string userID = e.Users[0].Id;
        string profileImageUrl = e.Users[0].ProfileImageUrl;

        TwitchConnectionStatus = $"Connected as {userName} ({userID})";
        ProfileImage = ImageHelpers.LoadFromUrl(profileImageUrl);

        App.Settings.GeneralSettings.ChannelID = userID;

        UserDataFetched?.Invoke(this, new TwitchUserDataEventArgs
        {
            DisplayName = userName,
            UserId = userID,
            ProfileImageUrl = profileImageUrl,
            ProfileImage = ProfileImage
        });
    }

    /// <summary>Returns false if Twitch says the login doesn't work anymore.</summary>
    private async Task<bool> ValidateAuthTokenAsync(string accessToken)
    {
        try
        {
            var t = await _api.Auth.ValidateAccessTokenAsync(accessToken);
            if (t != null)
            {
                AuthTokenValidatedCallback(t);
                return true;
            }
        }
        catch (Exception e) when (!IsRefused(e))
        {
            // Twitch couldn't be reached, which says nothing about the login.
            _logger.LogWarning($"Could not check the Twitch login: {e.GetType().Name}");
            return true;
        }

        Growl.Warning("Your Twitch login has expired, so channel point redemptions won't show. Connect your Twitch account again in the settings.");
        return false;
    }

    private static bool IsRefused(Exception e) =>
        e is BadScopeException or BadTokenException or TokenExpiredException;

    private void AuthTokenValidatedCallback(ValidateAccessTokenResponse e)
    {
        _logger.LogInformation("AuthTokenValidatedCallback");

        TimeSpan timeSpan = TimeSpan.FromSeconds(e.ExpiresIn);
        string expires = string.Format("{0} Days {1} Hours", timeSpan.Days, timeSpan.Hours);
        AuthTokenExpiration = "Expires in: " + expires;

        AccessTokenValidated?.Invoke(this, new AccessTokenValidatedEventArgs
        {
            Expires = expires,
            Login = e.Login,
            UserId = e.UserId,
            ClientId = e.ClientId,
        });
    }

    private void InitEventSub()
    {
        if (_isEventSubInit) return; // Already initialized
        if (App.Settings.GeneralSettings.RedemptionsEnabled == false)
        {
            _logger.LogInformation("EventSub is disabled in settings. Skipping initialization.");
            return;
        }
        if (string.IsNullOrEmpty(App.Settings.GeneralSettings.ChannelID))
        {
            _logger.LogWarning("Channel ID is not set in App.Settings.GeneralSettings. Cannot initialize EventSub.");
            Growl.Warning("Please setup the Twitch Connection in settings before enabling EventSub.");
            return;
        }
        if (string.IsNullOrEmpty(App.Settings.GeneralSettings.OAuthToken))
        {
            _logger.LogWarning("OAuth Token is not set in App.Settings.GeneralSettings. Cannot initialize EventSub.");
            Growl.Warning("Please setup the Twitch Connection in settings before enabling EventSub.");
            return;
        }

        _logger.LogInformation("Initializing Twitch EventSub WebSocket client for channel: " + App.Settings.GeneralSettings.ChannelID);

        // ensure no old subscriptions are hanging around
        UnsubscribeFromEvents();

        _eventSubWebsocketClient.WebsocketConnected += OnWebsocketConnected;
        _eventSubWebsocketClient.WebsocketDisconnected += OnWebsocketDisconnected;
        _eventSubWebsocketClient.WebsocketReconnected += OnWebsocketReconnected;
        _eventSubWebsocketClient.ErrorOccurred += OnErrorOccurred;
        _eventSubWebsocketClient.ChannelPointsCustomRewardRedemptionAdd += OnChannelPointsCustomRewardRedemptionAdd;
        _eventSubWebsocketClient.ChannelChatMessage += _eventSubWebsocketClient_ChannelChatMessage;

        _isEventSubInit = true;
        _retries = new EventSubRetries();
        _stopEventSub = new CancellationTokenSource();
        _toldUserItWorks = false;

        _logger.LogInformation("Connecting to EventSub...");
        _ = StartAsync(CancellationToken.None);
    }

    public void DisableEventSub()
    {
        _logger.LogInformation("User requested disabling Event Sub.");

        _ = StopEventSubAsync();
    }

    private async Task StopEventSubAsync()
    {
        // Unsubscribe first, so closing the connection doesn't make it reconnect.
        UnsubscribeFromEvents();
        _isEventSubInit = false;
        _userId = null;

        // Stop the active service (which disconnects the websocket)
        await StopAsync(CancellationToken.None);
    }

    private async Task _eventSubWebsocketClient_ChannelChatMessage(object sender, ChannelChatMessageArgs args)
    {
        var userName = args.Notification.Payload.Event.ChatterUserName;
        var message = args.Notification.Payload.Event.Message.Text;
        var fragments = args.Notification.Payload.Event.Message.Fragments;

        //foreach (var fragment in fragments) {
        //_logger.LogInformation($"Chat Fragment: {fragment.Text} (Type: {fragment.Type}) (Emote: {fragment.Emote.})");
        //}

        var evt = args.Notification.Payload.Event;

        //_logger.LogInformation($"Chat message from {userName}: {message}");
    }

    private async Task OnChannelPointsCustomRewardRedemptionAdd(object sender, ChannelPointsCustomRewardRedemptionArgs e)
    {
        var eventData = e.Notification.Payload.Event;
        _logger.LogInformation($"ChannelPointsCustomRewardRedemptionAdd: {eventData.Reward.Title} redeemed by {eventData.UserName} ({eventData.Reward.Cost})");
        if (!string.IsNullOrWhiteSpace(eventData.UserInput))
            _logger.LogInformation($"User Input: {eventData.UserInput}");

        ChannelPointsRewardRedeemed?.Invoke(this, e);
    }


    // --- WebSocket Events -------------------------------------------------------------
    private async Task OnWebsocketConnected(object sender, WebsocketConnectedArgs e)
    {
        _logger.LogInformation($"Websocket {_eventSubWebsocketClient.SessionId} connected!");

        // Twitch moves the subscriptions to the new connection when it asks for a reconnect.
        if (e.IsRequestedReconnect) return;

        CancellationToken stopped = _stopEventSub.Token;
        string userId = _userId;
        string sessionId = _eventSubWebsocketClient.SessionId;

        // subscribe to topics
        try
        {
            // create condition Dictionary
            // need BOTH broadcaster and moderator values or EventSub returns an Error!
            var condition = new Dictionary<string, string> { { "broadcaster_user_id", userId }, { "moderator_user_id", userId } };
            // Create and send EventSubscription
            await _api.Helix.EventSub.CreateEventSubSubscriptionAsync(
                    "channel.channel_points_custom_reward_redemption.add", 
                    "1", 
                    condition, 
                    EventSubTransportMethod.Websocket,
                    sessionId, 
                    accessToken: App.Settings.GeneralSettings.OAuthToken
                );
        }
        catch (Exception ex)
        {
            _logger.LogWarning($"[Twitch EventSub] Could not subscribe to redemptions: {ex.GetType().Name}: {ex.Message}");
            if (stopped.IsCancellationRequested) return;

            // Twitch closes a connection without subscriptions after 10 seconds, and then this tries again.
            // That can't help when Twitch refused the login. It would only reconnect forever.
            if (IsRefused(ex))
            {
                await StopEventSubAsync();
                Growl.Warning("Twitch refused to send channel point redemptions, so they won't show. Connect your Twitch account again in the settings.");
            }
            return;
        }

        if (stopped.IsCancellationRequested) return;

        _retries.SetWorking(DateTime.UtcNow);
        if (!_toldUserItWorks)
        {
            _toldUserItWorks = true;
            Growl.Info("Twitch EventSub connection established successfully.");
        }

        // Nothing uses these messages yet, so redemptions go on without them.
        try
        {
            var conditionChatMessage = new Dictionary<string, string> {
                { "broadcaster_user_id", userId },
                { "user_id", userId }
            };
            await _api.Helix.EventSub.CreateEventSubSubscriptionAsync(
                    "channel.chat.message", 
                    "1", 
                    conditionChatMessage, 
                    EventSubTransportMethod.Websocket,
                    sessionId, 
                    accessToken: App.Settings.GeneralSettings.OAuthToken
                );
        }
        catch (Exception ex)
        {
            _logger.LogWarning($"[Twitch EventSub] Could not subscribe to chat messages: {ex.GetType().Name}: {ex.Message}");
        }

        //await _twitchApi.Helix.EventSub.CreateEventSubSubscriptionAsync("channel.channel_points_automatic_reward_redemption.add", "2", condition, EventSubTransportMethod.Websocket,
        //_eventSubWebsocketClient.SessionId, accessToken: App.SettingsObject.GeneralSettings.OAuthToken);
        // for special Events you need to additionally add the AccessToken of the ChannelOwner to the request.
        // https://dev.twitch.tv/docs/eventsub/eventsub-subscription-types/
    }

    private async Task OnWebsocketDisconnected(object sender, EventArgs e)
    {
        _logger.LogWarning($"[Twitch EventSub] Websocket {_eventSubWebsocketClient.SessionId} disconnected!");
        await RetryAsync(_stopEventSub.Token);
    }

    private async Task RetryAsync(CancellationToken stopped)
    {
        while (!stopped.IsCancellationRequested && _retries.GetDelay(DateTime.UtcNow) is TimeSpan delay)
        {
            // Add jitter: a random small duration (e.g., 0 to 1 second) to prevent thundering herd
            delay += TimeSpan.FromMilliseconds(_random.Next(0, 1000));

            _logger.LogInformation($"[Twitch EventSub] Waiting {delay.TotalSeconds:0.0}s before the next reconnect attempt...");
            try
            {
                await Task.Delay(delay, stopped);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            try
            {
                if (await _eventSubWebsocketClient.ReconnectAsync())
                    return; // Successfully reconnected, exit the method.

                _logger.LogInformation("[Twitch EventSub] Reconnect attempt failed.");
            }
            catch (Exception ex)
            {
                _logger.LogInformation($"[Twitch EventSub] Reconnect attempt threw an exception: {ex.Message}");
            }
        }

        if (stopped.IsCancellationRequested) return;

        _logger.LogWarning("[Twitch EventSub] Failed to reconnect. Stopping retry efforts.");

        // This lets it start again when the chat reloads.
        await StopEventSubAsync();
        Growl.Error("Twitch EventSub connection lost. Please check your internet connection or Twitch Connection settings.");
    }

    // Reconnecting and errors only go to the log. On a bad connection they would fill the chat.
    private Task OnWebsocketReconnected(object sender, EventArgs e)
    {
        _logger.LogInformation($"Websocket {_eventSubWebsocketClient.SessionId} reconnected");
        return Task.CompletedTask;
    }

    private Task OnErrorOccurred(object sender, ErrorOccuredArgs e)
    {
        _logger.LogWarning($"Websocket {_eventSubWebsocketClient.SessionId} - Error occurred!\n{e.Message}\n{e.Exception}");
        return Task.CompletedTask;
    }

    // --- Cleanup Methods -------------------------------------------------------------

    public async Task DisconnectTwitchConnectionAsync()
    {
        _logger.LogInformation("User requested Twitch disconnection.");

        await StopEventSubAsync();

        // Clear sensitive data and settings
        App.Settings.GeneralSettings.ChannelID = string.Empty;
        App.Settings.GeneralSettings.OAuthToken = string.Empty;
        App.Settings.Persist();

        // Update the UI state
        TwitchConnectionStatus = "Not Connected";
        AuthTokenExpiration = "...";
        ProfileImage = null; // Or a default image
    }

    private void UnsubscribeFromEvents()
    {
        _logger.LogTrace("Unsubscribing from TwitchService events.");

        if (_eventSubWebsocketClient != null)
        {
            _eventSubWebsocketClient.WebsocketConnected -= OnWebsocketConnected;
            _eventSubWebsocketClient.WebsocketDisconnected -= OnWebsocketDisconnected;
            _eventSubWebsocketClient.WebsocketReconnected -= OnWebsocketReconnected;
            _eventSubWebsocketClient.ErrorOccurred -= OnErrorOccurred;
            _eventSubWebsocketClient.ChannelPointsCustomRewardRedemptionAdd -= OnChannelPointsCustomRewardRedemptionAdd;
            _eventSubWebsocketClient.ChannelChatMessage -= _eventSubWebsocketClient_ChannelChatMessage;
        }
    }

    public virtual void Dispose(bool disposing)
    {
        if (!_disposedValue)
        {
            if (disposing)
            {
                // TODO: dispose managed state (managed objects).
                _logger.LogInformation("Disposing TwitchService managed resources.");

                // Unsubscribe from all events to prevent memory leaks
                UnsubscribeFromEvents();
            }

            // TODO: free unmanaged resources (unmanaged objects) and override finalizer
            // TODO: set large fields to null
            _disposedValue = true;
        }
    }

    // finalizer only called by the GC if Dispose() is not called
    // It's a safety net if there's unmanaged resources
    // ~TwitchService()
    // {
    //     Dispose(disposing: false);
    // }

    public void Dispose()
    {
        // Don't change this code. Put cleanup code in 'Dispose(bool disposing)' method
        Dispose(disposing: true);
        GC.SuppressFinalize(this);
    }
}

public class AccessTokenValidatedEventArgs : EventArgs
{
    public string Expires { get; set; }
    public string Login { get; set; }
    public string UserId { get; set; }
    public string ClientId { get; set; }
}

public class TwitchUserDataEventArgs : EventArgs
{
    public string DisplayName { get; set; }
    public string UserId { get; set; }
    public string ProfileImageUrl { get; set; }
    public BitmapImage ProfileImage { get; set; }
}