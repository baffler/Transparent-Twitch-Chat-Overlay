# Transparent Twitch Chat Overlay
[![GitHub](https://img.shields.io/github/license/baffler/Transparent-Twitch-Chat-Overlay)](https://raw.githubusercontent.com/baffler/Transparent-Twitch-Chat-Overlay/master/LICENSE)
[![GitHub release (with filter)](https://img.shields.io/github/v/release/baffler/Transparent-Twitch-Chat-Overlay)](https://github.com/baffler/Transparent-Twitch-Chat-Overlay/releases)

.NET application for Windows that will display Twitch chat on top of a windowed or borderless windowed game. Typically would be used by single monitor streamers who need to see chat while playing.

**Be sure to check out the wiki** [at this link](https://github.com/baffler/Transparent-Twitch-Chat-Overlay/wiki). There's explanations on there on how to add different types of chat, Twitch and Youtube chat integrated together, show subs/followers/redemptions etc, how to show viewer count, or any widget you might need.

* To create an issue: https://github.com/baffler/Transparent-Twitch-Chat-Overlay/issues
* For feature requests or questions: https://github.com/baffler/Transparent-Twitch-Chat-Overlay/discussions

![Screenshot](https://i.imgur.com/keN4f9F.jpg)

## Installation and Usage
* Download the latest release from https://github.com/baffler/Transparent-Twitch-Chat-Overlay/releases
* You can download the Installer now to make it easier to install the program and it will automatically install the required dependencies ([WebView2 runtimes](https://go.microsoft.com/fwlink/p/?LinkId=2124703)).
* "Windows protected your PC" message may appear which is the Windows Defender Smart Screen. You'll need to click "More info" and then "Run anyway". You'll only have to do this the first time you launch it.
* The first time you launch it, the program asks whose chat to show. Enter the name of a Twitch channel. You don't need to log in
* The menu button at the top-left has the settings, zoom, widgets and more. "How to Use" in that menu shows the basics again
* You can move the application by clicking and dragging the black bar at the top, and you can resize it by clicking and dragging the grip at the bottom-right
* To hide the borders, click the crossed-out circle at the top-left or press Ctrl+Alt+F9. Your clicks then go to the game instead of the chat
* To get the borders back, press Ctrl+Alt+F9 again, right-click the icon next to the clock and pick "Hide/Show Border", or start the program again
* Run your game in windowed or borderless mode. The chat can't show on top of a game in exclusive fullscreen

![Screenshot](https://i.imgur.com/B3SDcrk.png)

## Adding widgets (subs/follows/viewer count/etc...)
Some commonly requested features can usually be added with widgets. Please check out the wiki for an explanation on how to do this: https://github.com/baffler/Transparent-Twitch-Chat-Overlay/wiki

## If the app says there's a problem with WebView2
The app shows chat with Microsoft's WebView2. If it can't, it says why and has a button to fix it.
* **"WebView2 needs a repair"**: Windows has it registered, but parts are missing. This can happen after a program removes Microsoft Edge. Installing it again the normal way fails with "already installed for the system", so the Repair button runs Microsoft's installer as administrator
* **"A file is blocked or damaged"**: this is about `WebView2Loader.dll`, which comes with the app, so installing WebView2 again doesn't help. Look for it in your antivirus's history or quarantine, restore it and allow it. If it's gone, download the app again
* If that doesn't help, click "Copy details for a bug report" and paste it into [a new issue](https://github.com/baffler/Transparent-Twitch-Chat-Overlay/issues)

## Star History

<a href="https://star-history.com/#baffler/Transparent-Twitch-Chat-Overlay&Date">
 <picture>
   <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/svg?repos=baffler/Transparent-Twitch-Chat-Overlay&type=Date&theme=dark" />
   <source media="(prefers-color-scheme: light)" srcset="https://api.star-history.com/svg?repos=baffler/Transparent-Twitch-Chat-Overlay&type=Date" />
   <img alt="Star History Chart" src="https://api.star-history.com/svg?repos=baffler/Transparent-Twitch-Chat-Overlay&type=Date" />
 </picture>
</a>