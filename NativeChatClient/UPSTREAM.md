# NativeChat Upstream Notes

## Purpose

NativeChatClient is the first-party local chat client used by Transparent Twitch Chat Overlay. It was originally forked and adapted from Cyan Chat, which was originally based on jChat.

## Upstream Sources

- Cyan Chat: https://github.com/Johnnycyan/cyan-chat
- jChat: https://github.com/giambaJ/jChat

## Upstream Tracking

- Upstream project: Cyan Chat
- Upstream remote: https://github.com/Johnnycyan/cyan-chat
- Original imported baseline: 26868c092c1d7752793b7bfccfe4ad223463eff6
- Last reviewed upstream commit: 26868c092c1d7752793b7bfccfe4ad223463eff6
- Last reviewed date:
- Notes: NativeChat has diverged substantially. Future upstream changes are reviewed and ported selectively.

## Local Ownership

This copy is maintained as first-party TTCO code. Upstream changes are reviewed and ported selectively rather than merged blindly.

## Major Local Changes

- Runs as a local WebView2-hosted chat client for TTCO.
- Receives settings from the WPF host through WebView2 messages.
- Uses TTCO settings instead of relying only on generated URL parameters.
- Uses local packaging and version metadata for WPF extraction and repair.
- Builds into files that are zipped and embedded by the WPF app.
- Supports TTCO chat filters, sound, highlights, and appearance settings.
- Removes or changes OBS/browser-source assumptions where needed.

## Compatibility Contract

The WPF host and NativeChat client communicate with WebView2 messages.

- Client to host: `NativeChatReady`
- Host to client: `config`
- Host to client: `credentials`

Current protocol version: `1`

Before changing this contract, update both the WPF provider and the NativeChat client.

## Update Procedure

1. Check upstream for relevant fixes.
2. Compare upstream against the recorded baseline.
3. Port only the changes that make sense for TTCO.
4. Avoid reintroducing URL-only, OBS-only, or remote-hosted assumptions.
5. Bump the version in `package.json` when users should receive a new asset pack.
6. Run `npm.cmd run build` on Windows, or `npm run build` from a non-PowerShell shell.
7. Verify `dist/version.json` and `dist/nativechat-manifest.json`.
8. Build the WPF app and confirm the embedded NativeChat zip is updated.
9. Test NativeChat inside WebView2.
10. Update this file with the new upstream baseline or reviewed date.

## Intentional Divergences

- TTCO owns the settings UI and persistence.
- The WPF app owns install, repair, rollback, and update behavior.
- OAuth tokens must not be logged.
- Runtime scripts should be bundled or pinned, not loaded from `latest` CDN URLs.
- The overlay must remain transparent and lightweight.
- Removed in 1.0.6 and not to be ported back: text-to-speech, YouTube chat and playback, the `img`, `video`, `rickroll` and `test` chat commands, and Chatterino badges. They were built for OBS or relied on Cyan Chat's server. `!chat refresh` and `!chat reload` remain, for mods and the broadcaster.
- Since 1.0.7 the page never receives the Twitch token: `TwitchAPI(path)` asks the host to make the call (protocol 2). A Content-Security-Policy allows only scripts shipped with the client, so upstream code that uses CDN scripts, inline handlers, or direct Helix calls must be adapted.
- Bundled versions: jQuery 4.1.0, Twemoji script 17.0.2 (emoji images still load from jsDelivr), and the fonts in `src/fonts/webfonts`. jQuery 4 needs quoted attribute selectors, such as `[data-id="..."]`.
- Since 1.0.8 chat says why it isn't working: `ShowChatProblem` in `src/v2/utils.js` covers a missing or wrong channel, no connection, and startup errors. The app covers missing, mismatched, or unresponsive chat files. New failure paths should show a message too.
- Since 1.0.9 the settings page (`src/index.html`) is TTCO's own Appearance page, not Cyan Chat's website. Its preview loads the style files in `src/v2/styles` and follows `Chat.load` and `Chat.write`, so a style change there shows up in both. The URL generator, Coloris and the page's own copies of the chat styles are gone.
- Since 1.0.11 there is no webpack and there are no npm packages. `build.js` copies the pages and the files they link to, plus `src/v2/styles` and `src/fonts/webfonts`, into `dist`. A file the chat loads by name from anywhere else must be added there.
- Since 1.0.13 messages are removed when they're 2000 pixels past the edge of the window, not when they touch it (`PRUNE_DISTANCE` in `src/v2/utils.js`). Upstream's rule removed long messages right away.
- Since 1.0.14 7TV emotes are read by `readSevenEmote` in `src/v2/sevenAPI.js`. Upstream takes the last image straight from the list, so one emote without images stops the rest of the set from loading.
- Since 1.0.14 personal 7TV emotes come from two small queries instead of the chatter's full 7TV profile, and `Chat.showPersonalEmotes` puts them into messages that are already on screen.
- `dist` isn't in git. After pulling or changing the client, run `npm run build` here before building the app. The app build stops if `dist` is a different version than `package.json`.

## License Notes

- Preserve upstream attribution.
- Keep license notices for inherited code and bundled third-party libraries.
- Keep bundled third-party library notices when build output includes them.
