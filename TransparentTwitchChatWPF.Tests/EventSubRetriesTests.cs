using TransparentTwitchChatWPF.Twitch;

namespace TransparentTwitchChatWPF.Tests;

[TestClass]
public class EventSubRetriesTests
{
    private static readonly DateTime _start = new(2026, 12, 27, 12, 0, 0, DateTimeKind.Utc);

    [TestMethod]
    public void WaitsLongerEachTimeAndThenGivesUp()
    {
        var retries = new EventSubRetries();

        foreach (int seconds in new[] { 1, 2, 4, 8, 16, 32, 60 })
            Assert.AreEqual(TimeSpan.FromSeconds(seconds), retries.GetDelay(_start));

        Assert.IsNull(retries.GetDelay(_start));
    }

    [TestMethod]
    public void StartsOverAfterAStableConnection()
    {
        var retries = new EventSubRetries();
        for (int i = 0; i < 5; i++)
            retries.GetDelay(_start);

        retries.SetWorking(_start);

        Assert.AreEqual(TimeSpan.FromSeconds(1), retries.GetDelay(_start.AddMinutes(1)));
        Assert.AreEqual(TimeSpan.FromSeconds(2), retries.GetDelay(_start.AddMinutes(1)));
    }

    [TestMethod]
    public void KeepsTryingButSlowsDownWhenTheConnectionKeepsDropping()
    {
        var retries = new EventSubRetries();
        DateTime now = _start;
        TimeSpan? delay = null;

        for (int i = 0; i < 20; i++)
        {
            retries.SetWorking(now);
            now = now.AddSeconds(12);
            delay = retries.GetDelay(now);
            Assert.IsNotNull(delay);
        }

        Assert.AreEqual(TimeSpan.FromMinutes(1), delay);
    }

    // The connection itself works each time here, but Twitch closes it because nothing was subscribed to.
    [TestMethod]
    public void GivesUpWhenItConnectsButNeverWorks()
    {
        var retries = new EventSubRetries();
        DateTime now = _start;

        for (int i = 0; i < 7; i++)
        {
            Assert.IsNotNull(retries.GetDelay(now));
            now = now.AddMinutes(2);
        }

        Assert.IsNull(retries.GetDelay(now));
    }
}
