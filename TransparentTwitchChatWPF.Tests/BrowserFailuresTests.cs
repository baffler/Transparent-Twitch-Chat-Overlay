using Microsoft.Web.WebView2.Core;
using TransparentTwitchChatWPF.Utils;

namespace TransparentTwitchChatWPF.Tests;

[TestClass]
public class BrowserFailuresTests
{
    private static readonly DateTime _start = new(2026, 12, 27, 12, 0, 0, DateTimeKind.Utc);

    private readonly BrowserFailures _failures = new();

    // WebView2 starts these again by itself. Closing widgets or loading the chat again would only make it worse.
    [TestMethod]
    [DataRow(CoreWebView2ProcessFailedKind.GpuProcessExited)]
    [DataRow(CoreWebView2ProcessFailedKind.UtilityProcessExited)]
    [DataRow(CoreWebView2ProcessFailedKind.SandboxHelperProcessExited)]
    [DataRow(CoreWebView2ProcessFailedKind.UnknownProcessExited)]
    public void LeavesAWorkingPageAlone(CoreWebView2ProcessFailedKind kind)
    {
        for (int i = 0; i < 10; i++)
            Assert.AreEqual(BrowserFix.None, FixAfter(i, kind));
    }

    [TestMethod]
    [DataRow(CoreWebView2ProcessFailedKind.BrowserProcessExited)]
    [DataRow(CoreWebView2ProcessFailedKind.RenderProcessExited)]
    [DataRow(CoreWebView2ProcessFailedKind.FrameRenderProcessExited)]
    public void ReplacesAPageThatIsGone(CoreWebView2ProcessFailedKind kind)
    {
        Assert.AreEqual(BrowserFix.Replace, FixAfter(0, kind));
    }

    // Without a limit, a page that always crashes would be loaded again forever.
    [TestMethod]
    public void AsksWhenItKeepsCrashing()
    {
        Assert.AreEqual(BrowserFix.Replace, FixAfter(0));
        Assert.AreEqual(BrowserFix.Replace, FixAfter(5));
        Assert.AreEqual(BrowserFix.ReplaceAfterAsking, FixAfter(10));

        // The user clicked OK, so it gets the same chances again
        Assert.AreEqual(BrowserFix.Replace, FixAfter(15));
    }

    [TestMethod]
    public void DoesNotAskForCrashesFarApart()
    {
        for (int i = 0; i < 10; i++)
            Assert.AreEqual(BrowserFix.Replace, FixAfter(i * 61));
    }

    [TestMethod]
    public void WaitsForAPageThatHangsShortly()
    {
        const CoreWebView2ProcessFailedKind hangs = CoreWebView2ProcessFailedKind.RenderProcessUnresponsive;

        Assert.AreEqual(BrowserFix.None, FixAfter(0, hangs));
        Assert.AreEqual(BrowserFix.None, FixAfter(10, hangs));

        // A new hang much later doesn't count together with the first one
        Assert.AreEqual(BrowserFix.None, FixAfter(600, hangs));
        Assert.AreEqual(BrowserFix.None, FixAfter(610, hangs));
        Assert.AreEqual(BrowserFix.Replace, FixAfter(620, hangs));
    }

    private BrowserFix FixAfter(int seconds, CoreWebView2ProcessFailedKind kind = CoreWebView2ProcessFailedKind.RenderProcessExited)
    {
        return _failures.GetFix(kind, _start.AddSeconds(seconds));
    }
}
