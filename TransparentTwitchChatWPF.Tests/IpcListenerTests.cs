using System.Collections.Concurrent;
using System.IO;
using System.IO.Pipes;
using System.Windows.Threading;
using TransparentTwitchChatWPF.Utils;

namespace TransparentTwitchChatWPF.Tests;

[TestClass]
public class IpcListenerTests
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(10);

    // Not the app's own name, because the app can be running while the tests run.
    private readonly string _pipeName = $"TransparentTwitchChatWPF_Test_{Guid.NewGuid():N}";

    private readonly BlockingCollection<string> _received = new();
    private readonly BlockingCollection<Exception> _appErrors = new();
    private Dispatcher _ui;
    private IpcListener _listener;

    [TestInitialize]
    public void StartUIThread()
    {
        var ready = new ManualResetEventSlim();
        var thread = new Thread(() =>
        {
            _ui = Dispatcher.CurrentDispatcher;
            _ui.UnhandledException += (_, e) =>
            {
                _appErrors.Add(e.Exception);
                e.Handled = true;
            };
            ready.Set();
            Dispatcher.Run();
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        ready.Wait();
    }

    [TestCleanup]
    public void Stop()
    {
        _listener?.Dispose();
        _ui.InvokeShutdown();
    }

    [TestMethod]
    public async Task PassesOnWhatLaunchesSend()
    {
        Listen(args => _received.Add(string.Join(" ", args)));

        await Launch("/toggleborders");
        AssertReceived("/toggleborders");

        await Launch("/settings", "/resetwindow");
        AssertReceived("/settings /resetwindow");

        await Launch();
        AssertReceived(IpcManager.ShowWindowCommand);
    }

    // It used to stop for good, so the overlay couldn't be brought back by starting the app again.
    [TestMethod]
    public async Task KeepsListeningAfterTheAppFails()
    {
        Listen(args =>
        {
            _received.Add(args[0]);
            if (args[0] == "/settings") throw new InvalidOperationException("Settings are broken");
        });

        await Launch("/settings");
        AssertReceived("/settings");
        Assert.IsTrue(_appErrors.TryTake(out Exception error, _timeout), "The app never got to report the error.");
        Assert.AreEqual("Settings are broken", error.Message);

        await Launch("/toggleborders");
        AssertReceived("/toggleborders");
        await Launch();
        AssertReceived(IpcManager.ShowWindowCommand);
    }

    [TestMethod]
    public async Task KeepsListeningWhileAWindowIsOpen()
    {
        DispatcherFrame openWindow = null;
        bool wasClosed = false;
        Listen(args =>
        {
            _received.Add(args[0]);
            if (args[0] != "/settings") return;

            // Waits like ShowDialog does
            openWindow = new DispatcherFrame();
            Dispatcher.PushFrame(openWindow);
            wasClosed = true;
        });

        await Launch("/settings");
        AssertReceived("/settings");
        await Launch("/toggleborders");
        AssertReceived("/toggleborders");

        Assert.IsFalse(wasClosed);
        Assert.IsEmpty(_appErrors);
        openWindow.Continue = false;
    }

    [TestMethod]
    public async Task KeepsListeningAfterALaunchThatSendsNothing()
    {
        Listen(args => _received.Add(args[0]));

        for (int i = 0; i < 3; i++)
            await ConnectAndLeave();

        await Launch("/toggleborders");
        AssertReceived("/toggleborders");
    }

    // Windows reports an error for this one, and the same pipe can't be used again after it.
    [TestMethod]
    public async Task RecoversWhenALaunchIsGoneBeforeItListens()
    {
        _listener = new IpcListener(_pipeName, _ui, args => _received.Add(args[0]));
        await ConnectAndLeave();
        _listener.Start();

        await Launch("/toggleborders");
        AssertReceived("/toggleborders");
    }

    [TestMethod]
    public async Task StopsWhenDisposed()
    {
        Listen(args => _received.Add(args[0]));
        await Launch("/toggleborders");
        AssertReceived("/toggleborders");

        _listener.Dispose();

        Assert.IsFalse(await IpcManager.SendArgumentsToFirstInstance(["/toggleborders"], _pipeName));

        // The name is free for the next start of the app.
        Listen(args => _received.Add(args[0]));
        await Launch("/settings");
        AssertReceived("/settings");
    }

    [TestMethod]
    public void OnlyOneCanListen()
    {
        Listen(_ => { });

        Assert.ThrowsExactly<IOException>(() => new IpcListener(_pipeName, _ui, _ => { }));
    }

    private void Listen(Action<string[]> onArguments)
    {
        _listener = new IpcListener(_pipeName, _ui, onArguments);
        _listener.Start();
    }

    // Tries again for a while, because a real launch gives up quickly and the PC running the tests can be slow.
    private async Task Launch(params string[] args)
    {
        DateTime end = DateTime.UtcNow + _timeout;
        while (!await IpcManager.SendArgumentsToFirstInstance(args, _pipeName))
            Assert.IsTrue(DateTime.UtcNow < end, "Nothing is listening.");
    }

    private async Task ConnectAndLeave()
    {
        using var client = new NamedPipeClientStream(".", _pipeName, PipeDirection.Out);
        await client.ConnectAsync(_timeout, CancellationToken.None);
    }

    private void AssertReceived(string expected)
    {
        Assert.IsTrue(_received.TryTake(out string received, _timeout), $"The app never received '{expected}'.");
        Assert.AreEqual(expected, received);
    }
}
