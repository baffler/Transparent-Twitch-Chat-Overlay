# v1.2.1

This update fixes chat that stops updating, missing 7TV emotes, repeated Twitch notices and a crash at startup.

**Updating from v1.2.0:** your settings are kept, and there's nothing to set up again.

**Updating from v1.1.7 or older:** read the [v1.2.0 notes](https://github.com/baffler/Transparent-Twitch-Chat-Overlay/releases/tag/v1.2.0) first. They explain how to back up your settings and what changes in your chat.

## Fixed

### NativeChat

- **Chat could stop without saying so.** If the connection to Twitch goes silent, chat now reconnects by itself within about two minutes. Messages sent in between don't show up.
- **7TV emotes showed as text.** One broken emote stopped the ones after it from loading ([issue 487](https://github.com/baffler/Transparent-Twitch-Chat-Overlay/issues/487)).
- **Personal 7TV emotes were missing from someone's first messages.** They now appear after about a second. Looking them up also uses much less data, which helps in busy chats.
- **Long messages disappeared right away.** They now scroll off like any other message. Making the window smaller and then bigger again no longer loses messages either.
- **Old messages didn't fade out** while the "Twitch features limited" notice was above them. The notice now fades too.

### App

- **"Twitch EventSub connection established successfully" kept repeating in chat.** This happened when your Twitch login had expired. You now get one warning instead. To fix the login, connect Twitch again in Settings > Chat.
- **Browser crashes closed widgets and stopped the chat.** Both now reload by themselves in the same place. You only see a message if it keeps crashing.
- **The app crashed at startup if an older version was still open,** with error 0x8007139F ("The group or resource is not in the correct state"). It now asks you to close the other copy, then tries again.
- **The taskbar menu could stop working,** and starting the app again didn't bring back hidden borders. Both now keep working, also while the settings are open.

## Good to know

- Reconnecting by itself only works in NativeChat, not in the Twitch popout, Custom URL or widgets.
- If your chat still stops, please [open an issue](https://github.com/baffler/Transparent-Twitch-Chat-Overlay/issues). Include your chat type (Settings > Chat) and whether minimizing the window brings the messages back.

# v1.2.0

This update has a new built-in chat, a new settings window, and fixes for lost settings and WebView2 problems.

## Before you update

**Portable version:** copy your settings somewhere safe first. Close the app, open the folder you extracted it to, and copy `current\settings`. The update should bring your settings along, but in v1.1.7 they're stored in a folder that updates replace, so on a very slow PC they could get lost. If they're missing afterwards, close the app and put your copy's files in the new `settings` folder next to `current`.

If your portable version is v1.1.0 to v1.1.4, this version starts with empty settings. Your old ones are still in `%APPDATA%\TransparentTwitchChatWPF`. To use them, close the app and copy the `.json` files from there into the new `settings` folder.

**Installed version:** your settings are kept. For a backup, copy the `.json` files from `%APPDATA%\TransparentTwitchChatWPF`.

These files can contain your Twitch login, so don't share them.

## If you used KapChat or jCyan

The update switches you to NativeChat, the new built-in chat.

- **What carries over:** your channel name, filters, highlight colors, blocked users, chat sound and Twitch login. If it doesn't know your channel, the app asks for it.
- **What to set up again:** the look of your chat. KapChat's theme, fade time and custom CSS and jCyan's options don't apply to NativeChat. Pick a new look in Settings > Appearance.
- **Old messages fade out after 6 minutes** unless you change or turn that off in Settings > Appearance.
- **To go back to KapChat,** pick "KapChat (old)" in Settings > Chat. Its settings are still there. jCyan is no longer included.

Twitch popout and Custom URL users stay on the chat they had.

## New

- **NativeChat:** comes with the app and doesn't need a Twitch login. It shows 7TV, BetterTTV and FrankerFaceZ emotes, and you can change the font, size, outline, shadow, badges, pronouns and more, with a preview.
- **New settings window:** everything is in one place, with a page for each topic. Widgets are listed there too, so you can edit or remove them.
- **Easier start:** new users only have to enter a channel name. "How to Use" in the menu explains the basics at any time.
- **Another way to get the borders back:** if they're hidden, start the app again. This doesn't work if you allow multiple instances.
- **Better Twitch popout style:** the default look is easier to read.
- **Clearer crash message:** it says what went wrong and can open a bug report with the details filled in.

## Fixed

- Updates could erase the settings of portable copies. Settings are now kept outside the folder that updates replace.
- The WebView2 screen that kept coming back after installing it. The app now says what's wrong and can repair it.
- Custom hotkeys went back to the defaults after a restart.
- Switching the chat type could erase your Custom URL and custom CSS.
- The Twitch login was lost if you left the settings page before approving it in the browser.
- An error message at every start without internet.
- The app could crash at startup if you had only just closed it.
- Updating straight from v1.0.4 started with empty settings.

## Good to know

- NativeChat may show "Twitch features limited" if you haven't connected Twitch. Chat still works. Connecting is optional: it adds channel badges and cheer emotes, and channel point redemptions need it.
- If you go back to v1.1.7, your widget settings and window positions reset, so keep that backup.
- "Migrate Settings" is gone from the widget menu. It was only for widgets made before v1.1.7.
- Windows may show "Windows protected your PC" when you run the installer. Click "More info", then "Run anyway".

If something doesn't work, please [open an issue](https://github.com/baffler/Transparent-Twitch-Chat-Overlay/issues).
