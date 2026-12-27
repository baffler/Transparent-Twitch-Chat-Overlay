using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Windows.Threading;

namespace TransparentTwitchChatWPF.Utils;

/// <summary>
/// Receives the arguments of later launches of the app, until it's disposed.
/// </summary>
public sealed class IpcListener : IDisposable
{
    // Keeps a pipe that always fails from becoming a busy loop.
    private static readonly TimeSpan _retryDelay = TimeSpan.FromSeconds(1);

    private readonly string _pipeName;
    private readonly Dispatcher _dispatcher;
    private readonly Action<string[]> _onArguments;

    private readonly object _pipeLock = new();
    private NamedPipeServerStream _pipe;
    private volatile bool _isStopped;

    /// <summary>
    /// Claims the pipe name. Throws if another instance of the app already has it.
    /// </summary>
    public IpcListener(string pipeName, Dispatcher dispatcher, Action<string[]> onArguments)
    {
        _pipeName = pipeName;
        _dispatcher = dispatcher;
        _onArguments = onArguments;
        _pipe = CreatePipe();
    }

    public void Start() => Task.Run(ListenAsync);

    public void Dispose()
    {
        _isStopped = true;
        ClosePipe();
    }

    private async Task ListenAsync()
    {
        SimpleFileLogger.Log("Server starting to listen for connections...");

        while (!_isStopped)
        {
            try
            {
                string message = await ReceiveAsync(GetPipe());
                if (string.IsNullOrEmpty(message)) continue;

                string[] args = message.Split("|||");

                // Not waited for, because this can open the settings window, and later launches have to work until it's closed.
                // It also means that an error in the app is reported like any other, and doesn't end up here.
                _ = _dispatcher.BeginInvoke(() => _onArguments(args));
            }
            catch (Exception ex)
            {
                if (_isStopped) break;

                SimpleFileLogger.Log($"!!! Server failed to receive a message, and will try again: {ex.GetType().Name} - {ex.Message}");
                await Task.Delay(_retryDelay);

                // It can't always be used again after an error, so the next attempt gets a new one.
                ClosePipe();
            }
        }

        SimpleFileLogger.Log("Server has stopped listening.");
    }

    private static async Task<string> ReceiveAsync(NamedPipeServerStream pipe)
    {
        await pipe.WaitForConnectionAsync();
        SimpleFileLogger.Log("Server detected a client connection.");

        using var reader = new StreamReader(pipe, Encoding.UTF8, true, 1024, leaveOpen: true);
        string message = await reader.ReadToEndAsync();
        SimpleFileLogger.Log($"Server received message: {message}");

        // Disconnect to allow the pipe to be used by the next client.
        pipe.Disconnect();
        return message;
    }

    private NamedPipeServerStream CreatePipe() =>
        new(_pipeName, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);

    private NamedPipeServerStream GetPipe()
    {
        lock (_pipeLock)
        {
            ObjectDisposedException.ThrowIf(_isStopped, this);
            return _pipe ??= CreatePipe();
        }
    }

    private void ClosePipe()
    {
        lock (_pipeLock)
        {
            _pipe?.Dispose();
            _pipe = null;
        }
    }
}
