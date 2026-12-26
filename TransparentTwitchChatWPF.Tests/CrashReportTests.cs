using System.IO;
using System.Runtime.InteropServices;
using System.Web;
using TransparentTwitchChatWPF.Utils;

namespace TransparentTwitchChatWPF.Tests;

[TestClass]
public class CrashReportTests
{
    [TestMethod]
    public void ReasonComesFromTheInnermostException()
    {
        var report = new CrashReport(new TypeInitializationException("Something", new InvalidOperationException("The real problem.")));

        Assert.AreEqual("The real problem.", report.Reason);
        StringAssert.Contains(report.Details, nameof(TypeInitializationException));
    }

    // Windows describes 0x800700AA as "The requested resource is in use", but the exception said this.
    [TestMethod]
    public void WindowsErrorsGetTheTextFromWindows()
    {
        var report = new CrashReport(new COMException("Expecting object to be local", unchecked((int)0x800700AA)));

        Assert.AreEqual(new System.ComponentModel.Win32Exception(0xAA).Message, report.Reason);
        StringAssert.Contains(report.Details, "0x800700AA");
    }

    [TestMethod]
    public void OtherComErrorsKeepTheirText()
    {
        Assert.AreEqual("Not a Windows error", new CrashReport(new COMException("Not a Windows error", unchecked((int)0x80040154))).Reason);
    }

    [TestMethod]
    public void HidesTheUserFolder()
    {
        string folder = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var report = new CrashReport(new IOException($@"Can't open {folder.ToUpper()}\settings.json"));

        Assert.AreEqual(@"Can't open %USERPROFILE%\settings.json", report.Reason);
        Assert.IsFalse(report.Details.Contains(folder, StringComparison.OrdinalIgnoreCase));
        Assert.IsFalse(Uri.UnescapeDataString(report.IssueUrl).Contains(folder, StringComparison.OrdinalIgnoreCase));
    }

    [TestMethod]
    public void IssueLinkHasTheWholeReport()
    {
        var report = new CrashReport(new InvalidOperationException("Broken & bad #1"));
        var query = HttpUtility.ParseQueryString(new Uri(report.IssueUrl).Query);

        Assert.AreEqual("Crash: Broken & bad #1", query["title"]);
        StringAssert.Contains(query["body"], report.Details.ReplaceLineEndings("\n"));
    }

    [TestMethod]
    [DataRow(100_000)]
    [DataRow(3_000)]
    public void IssueLinkIsNeverTooLong(int length)
    {
        var report = new CrashReport(new InvalidOperationException(new string('<', length)));

        Assert.IsTrue(report.IssueUrl.Length <= CrashReport.MaxIssueUrlLength);
        StringAssert.Contains(Uri.UnescapeDataString(report.IssueUrl), "Copy details");
        StringAssert.Contains(report.Details, new string('<', length));
    }
}
