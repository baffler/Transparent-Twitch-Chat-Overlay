using System.Runtime.InteropServices;

namespace TransparentTwitchChatWPF.Tests;

[TestClass]
public class WebView2EnvironmentManagerTests
{
    // 0x800700AA: a browser that's still closing. 0x8007139F: one that was started with other options, like an older version's.
    [TestMethod]
    [DataRow(0x800700AA)]
    [DataRow(0x8007139F)]
    public void WaitsForAnotherBrowser(uint error)
    {
        Assert.IsTrue(WebView2EnvironmentManager.IsFolderInUse(new COMException("In use", unchecked((int)error))));
    }

    // Waiting can't fix these, so they have to be reported right away.
    [TestMethod]
    public void OtherErrorsAreNotAnotherBrowser()
    {
        const int accessDenied = unchecked((int)0x80070005);

        Assert.IsFalse(WebView2EnvironmentManager.IsFolderInUse(new COMException("Access denied", accessDenied)));
        Assert.IsFalse(WebView2EnvironmentManager.IsFolderInUse(new InvalidOperationException()));
        Assert.IsFalse(WebView2EnvironmentManager.IsFolderInUse(null));
    }
}
