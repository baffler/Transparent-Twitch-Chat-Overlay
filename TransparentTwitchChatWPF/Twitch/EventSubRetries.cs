namespace TransparentTwitchChatWPF.Twitch;

/// <summary>
/// Decides how long to wait before connecting to EventSub again, and when to stop trying.
/// </summary>
public class EventSubRetries
{
    private const int _maxFailures = 7;
    private static readonly TimeSpan _firstDelay = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan _maxDelay = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan _stableAfter = TimeSpan.FromMinutes(1);

    private int _failures;
    private TimeSpan _nextDelay = _firstDelay;
    private DateTime? _workingSince;

    /// <summary>Call this once events are coming in. Only being connected isn't enough.</summary>
    public void SetWorking(DateTime now)
    {
        _failures = 0;
        _workingSince = now;
    }

    /// <summary>Call this before every try. Returns null when it's time to give up.</summary>
    public TimeSpan? GetDelay(DateTime now)
    {
        // A connection that keeps dropping quickly has to wait longer each time.
        if (now - _workingSince >= _stableAfter)
            _nextDelay = _firstDelay;
        _workingSince = null;

        if (_failures >= _maxFailures)
            return null;
        _failures++;

        TimeSpan delay = _nextDelay;
        _nextDelay = delay * 2 < _maxDelay ? delay * 2 : _maxDelay;
        return delay;
    }
}
