using Microsoft.Web.WebView2.Core;

namespace TransparentTwitchChatWPF.Utils;

public enum BrowserFix
{
    /// <summary>The page is still there, so there's nothing to do.</summary>
    None,

    /// <summary>The page is gone. Load it again in a new browser.</summary>
    Replace,

    /// <summary>It keeps failing, so tell the user before loading it again.</summary>
    ReplaceAfterAsking
}

/// <summary>
/// Decides what to do when one of WebView2's processes fails. Every browser control needs its own.
/// </summary>
public class BrowserFailures
{
    private const int _maxQuietFixes = 2;
    private static readonly TimeSpan _fixesCountFor = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan _maxHang = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan _maxGapInHang = TimeSpan.FromMinutes(1);

    private readonly Queue<DateTime> _fixes = new();
    private DateTime _hangStarted;
    private DateTime _hangLastSeen;

    public BrowserFix GetFix(CoreWebView2ProcessFailedKind kind, DateTime now)
    {
        switch (kind)
        {
            case CoreWebView2ProcessFailedKind.BrowserProcessExited:
            case CoreWebView2ProcessFailedKind.RenderProcessExited:
            case CoreWebView2ProcessFailedKind.FrameRenderProcessExited:
                break;

            // A busy PC can cause this too, and then the page goes on by itself. WebView2 repeats it while the page hangs.
            case CoreWebView2ProcessFailedKind.RenderProcessUnresponsive:
                if (now - _hangLastSeen > _maxGapInHang)
                    _hangStarted = now;
                _hangLastSeen = now;

                if (now - _hangStarted < _maxHang)
                    return BrowserFix.None;
                break;

            // WebView2 starts the others again by itself, like the graphics process after a driver problem.
            default:
                return BrowserFix.None;
        }

        _hangLastSeen = default;

        while (_fixes.Count > 0 && now - _fixes.Peek() > _fixesCountFor)
            _fixes.Dequeue();

        if (_fixes.Count >= _maxQuietFixes)
        {
            _fixes.Clear();
            return BrowserFix.ReplaceAfterAsking;
        }

        _fixes.Enqueue(now);
        return BrowserFix.Replace;
    }
}
