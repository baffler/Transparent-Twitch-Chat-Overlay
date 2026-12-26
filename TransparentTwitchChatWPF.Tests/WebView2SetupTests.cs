using Microsoft.Web.WebView2.Core;
using TransparentTwitchChatWPF.Utils;

namespace TransparentTwitchChatWPF.Tests;

[TestClass]
public class WebView2SetupTests
{
    private static readonly WebView2InstallAttempt _failed = new("error 0x80040828", AsAdmin: false);
    private static readonly WebView2InstallAttempt _failedAsAdmin = new("error 0x80070002", AsAdmin: true);

    [TestMethod]
    public void NoErrorIsNoProblem()
    {
        Assert.AreEqual(WebView2Problem.None, WebView2Setup.GetProblem(null, isRegistered: true, _failed));
    }

    [TestMethod]
    public void OffersToInstallWhenItIsNotThere()
    {
        var error = new WebView2RuntimeNotFoundException();

        Assert.AreEqual(WebView2Problem.NotInstalled, WebView2Setup.GetProblem(error, isRegistered: false, null));
        Assert.AreEqual(WebView2Problem.InstallFailed, WebView2Setup.GetProblem(error, isRegistered: false, _failed));
    }

    // Microsoft's installer says "already installed for the system" here, unless it runs as administrator.
    [TestMethod]
    public void RepairsAsAdminWhenOnlyTheRegistrationIsLeft()
    {
        var error = new WebView2RuntimeNotFoundException();

        Assert.AreEqual(WebView2Problem.NeedsRepair, WebView2Setup.GetProblem(error, isRegistered: true, null));
        Assert.AreEqual(WebView2Problem.NeedsRepair, WebView2Setup.GetProblem(error, isRegistered: true, _failed));
        Assert.AreEqual(WebView2Problem.RepairFailed, WebView2Setup.GetProblem(error, isRegistered: true, _failedAsAdmin));
    }

    // Installing WebView2 can't fix the app's own file, so it must not be offered.
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void BlockedLoaderIsNotAMissingInstall(bool isRegistered)
    {
        Assert.AreEqual(WebView2Problem.LoaderBlocked, WebView2Setup.GetProblem(new DllNotFoundException(), isRegistered, _failed));
        Assert.AreEqual(WebView2Problem.LoaderBlocked, WebView2Setup.GetProblem(new BadImageFormatException(), isRegistered, null));
    }

    [TestMethod]
    public void OtherErrorsAreNotAMissingInstall()
    {
        Assert.AreEqual(WebView2Problem.Unknown, WebView2Setup.GetProblem(new InvalidOperationException(), isRegistered: false, null));
    }

    [TestMethod]
    public void DetailsHaveTheCauseButNotTheUserFolder()
    {
        string folder = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var error = new DllNotFoundException($@"Can't load {folder}\WebView2Loader.dll");

        string details = WebView2Setup.GetDetails(WebView2Problem.LoaderBlocked, error, _failedAsAdmin);

        StringAssert.Contains(details, nameof(WebView2Problem.LoaderBlocked));
        StringAssert.Contains(details, "Installer (as administrator): error 0x80070002");
        StringAssert.Contains(details, nameof(DllNotFoundException));
        Assert.IsFalse(details.Contains(folder, StringComparison.OrdinalIgnoreCase));
    }
}
