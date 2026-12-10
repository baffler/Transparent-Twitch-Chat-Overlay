using System.Drawing;
using System.IO;
using System.Text.Json;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;

namespace TransparentTwitchChatWPF.Chats;

internal sealed class KickChatReader : IDisposable
{
    private readonly Uri _chatUrl;
    private readonly Action<string, string> _status;
    private readonly Action<string, string, bool> _message;
    private readonly DispatcherTimer _watchdog;
    private CoreWebView2Controller _controller;
    private bool _ready;
    private bool _disposed;

    public KickChatReader(string channel, Action<string, string> status, Action<string, string, bool> message)
    {
        _chatUrl = new Uri($"https://kick.com/popout/{channel}/chat");
        _status = status;
        _message = message;
        _watchdog = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        _watchdog.Tick += (_, _) => Retry();
    }

    public async Task StartAsync(CoreWebView2Environment environment, IntPtr owner)
    {
        var options = environment.CreateCoreWebView2ControllerOptions();
        options.ProfileName = "KickChat";
        var controller = await environment.CreateCoreWebView2ControllerAsync(owner, options);
        if (_disposed)
        {
            controller.Close();
            return;
        }

        _controller = controller;
        // Give the popout enough space to render its virtualized message list.
        controller.Bounds = new Rectangle(0, 0, 420, 560);
        controller.IsVisible = false;
        var core = controller.CoreWebView2;
        core.Settings.AreHostObjectsAllowed = false;
        core.Settings.AreDefaultScriptDialogsEnabled = false;
        core.IsMuted = true;
        core.NavigationStarting += (_, args) => args.Cancel = !IsChatPage(args.Uri);
        core.NewWindowRequested += (_, args) => args.Handled = true;
        core.PermissionRequested += (_, args) => args.State = CoreWebView2PermissionState.Deny;
        core.DownloadStarting += (_, args) => args.Cancel = true;
        core.WebMessageReceived += OnMessage;
        core.NavigationCompleted += (_, args) =>
        {
            if (!_disposed && (!args.IsSuccess || args.HttpStatusCode >= 400))
                _status("error", "chat unavailable. Tentando novamente…");
        };
        core.ProcessFailed += (_, _) =>
        {
            if (!_disposed) _status("error", "reopen Multichat to reconnect.");
        };

        var scriptPath = Path.Combine(AppContext.BaseDirectory, "browser", "kick-reader.js");
        await core.AddScriptToExecuteOnDocumentCreatedAsync(await File.ReadAllTextAsync(scriptPath));
        if (_disposed) return;
        core.Navigate(_chatUrl.AbsoluteUri);
        _watchdog.Start();
    }

    private bool IsChatPage(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps || !uri.IsDefaultPort ||
            uri.Host is not ("kick.com" or "www.kick.com"))
            return false;
        var path = uri.AbsolutePath.TrimEnd('/');
        return path == _chatUrl.AbsolutePath || path.EndsWith(_chatUrl.AbsolutePath, StringComparison.Ordinal);
    }

    private void OnMessage(object sender, CoreWebView2WebMessageReceivedEventArgs args)
    {
        if (_disposed || !IsChatPage(args.Source)) return;
        using var document = JsonDocument.Parse(args.WebMessageAsJson);
        var data = document.RootElement;
        if (data.ValueKind != JsonValueKind.Object ||
            !data.TryGetProperty("type", out var kind) || kind.ValueKind != JsonValueKind.String) return;
        if (kind.GetString() == "ready")
        {
            _ready = true;
            _status("connected", "");
        }
        else if (kind.GetString() == "message" &&
                 data.TryGetProperty("username", out var user) && user.ValueKind == JsonValueKind.String &&
                 data.TryGetProperty("text", out var text) && text.ValueKind == JsonValueKind.String &&
                 user.GetString() is { Length: > 0 and <= 100 } username &&
                 text.GetString() is { Length: > 0 and <= 2500 } message)
        {
            var history = data.TryGetProperty("history", out var replay) && replay.ValueKind == JsonValueKind.True;
            _message(username, message, history);
        }
    }

    private void Retry()
    {
        if (_disposed || _ready || _controller == null) return;
        _status("reconnecting", "");
        _controller.CoreWebView2.Navigate(_chatUrl.AbsoluteUri);
    }

    public void Dispose()
    {
        _disposed = true;
        _watchdog.Stop();
        _controller?.Close();
        _controller = null;
    }
}
