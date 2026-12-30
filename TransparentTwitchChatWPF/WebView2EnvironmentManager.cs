using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;

namespace TransparentTwitchChatWPF;

public static class WebView2EnvironmentManager
{
    private const int ErrorBusy = unchecked((int)0x800700AA);

    // "The group or resource is not in the correct state to perform the requested operation."
    // The browser that's running was started with other options than the ones below.
    private const int ErrorInvalidState = unchecked((int)0x8007139F);

    private static Task<CoreWebView2Environment> _environmentTask;

    public static Task<CoreWebView2Environment> GetEnvironmentAsync()
    {
        // If the task is null, create it. This ensures the environment is only created once.
        if (_environmentTask == null)
        {
            // Every copy of the app shares the folder, and WebView2 only lets them if these options are the same.
            // After changing them, the app can't start while an older version is open. See IsFolderInUse.
            var options = new CoreWebView2EnvironmentOptions()
            {
                AdditionalBrowserArguments = "--autoplay-policy=no-user-gesture-required --disable-background-timer-throttling --msWebView2CancelInitialNavigation"
            };

            string userDataFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TransparentTwitchChatWPF");
            _environmentTask = CoreWebView2Environment.CreateAsync(null, userDataFolder, options);
        }

        return _environmentTask;
    }

    /// <summary>
    /// True if the browser couldn't start because another one is still using the folder.
    /// It can belong to another copy of the app, or to one that was just closed.
    /// </summary>
    public static bool IsFolderInUse(Exception error)
    {
        return error is COMException { HResult: ErrorBusy or ErrorInvalidState };
    }

    /// <summary>
    /// Makes the next call create a new environment. Use this when the browser couldn't start.
    /// </summary>
    public static void Reset()
    {
        _environmentTask = null;
    }
}