// IpcManager.cs
using System;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Threading;
using TransparentTwitchChatWPF.Utils;

namespace TransparentTwitchChatWPF;

public static class IpcManager
{
    // A unique pipe name
    private const string PipeName = "TransparentTwitchChatWPF_Pipe_7A6C5D4B";

    // A special command to just activate the existing window.
    public const string ShowWindowCommand = "::SHOW_WINDOW_COMMAND::";

    private static IpcListener _listener;

    public static event Action<string[]> ArgumentsReceived;

    /// <summary>
    /// Has to be called on the UI thread, because that's where <see cref="ArgumentsReceived"/> is raised.
    /// </summary>
    public static bool StartServer()
    {
        try
        {
            // Create the server. If this fails, another instance is running.
            _listener = new IpcListener(PipeName, Dispatcher.CurrentDispatcher, args => ArgumentsReceived?.Invoke(args));
            SimpleFileLogger.Log("NamedPipeServerStream created successfully in StartServer().");
            _listener.Start();
            return true; // We are the first instance.
        }
        catch (IOException ex)
        {
            SimpleFileLogger.Log($"IOException in StartServer(). Another instance is likely running. Message: {ex.Message}");
            // IOException means the pipe name is already in use.
            return false; // We are a subsequent instance.
        }
        catch (Exception ex)
        {
            SimpleFileLogger.Log($"!!! UNEXPECTED Exception in StartServer(): {ex.GetType().Name} - {ex.Message}");
            return false;
        }
    }

    public static async Task<bool> SendArgumentsToFirstInstance(string[] args, string pipeName = PipeName)
    {
        try
        {
            using (var pipeClient = new NamedPipeClientStream(".", pipeName, PipeDirection.Out))
            {
                SimpleFileLogger.Log("Client trying to connect to pipe server...");
                // Set a short timeout.
                await pipeClient.ConnectAsync(200);

                if (pipeClient.IsConnected)
                {
                    SimpleFileLogger.Log("Client connected successfully.");
                    // Join all args into a single string to send.
                    var message = args.Length > 0 ? string.Join("|||", args) : ShowWindowCommand;

                    using (var writer = new StreamWriter(pipeClient, Encoding.UTF8))
                    {
                        await writer.WriteAsync(message);
                        await writer.FlushAsync();
                    }
                    SimpleFileLogger.Log("Client finished sending message.");
                    return true;
                }
                SimpleFileLogger.Log("Client failed to connect within the timeout.");
            }
        }
        catch (Exception ex)
        {
            SimpleFileLogger.Log($"!!! Client experienced an exception: {ex.GetType().Name} - {ex.Message}");
        }
        return false;
    }

    public static void StopServer()
    {
        _listener?.Dispose();
        _listener = null;
    }
}