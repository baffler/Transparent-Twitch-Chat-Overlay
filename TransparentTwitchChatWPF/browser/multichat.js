(() => {
    "use strict";

    const messages = document.getElementById("messages");
    const hint = document.getElementById("setup-hint");
    const indicators = {
        Twitch: document.getElementById("twitch-status"),
        Kick: document.getElementById("kick-status")
    };
    const hideStatusTimers = new Map();
    const fadeTimers = new Map();
    const stateLabels = { connecting: "connecting…", connected: "connected",
        reconnecting: "reconnecting…", error: "unavailable" };
    let socket;
    let reconnectTimer;
    let attempt = 0;
    let twitchChannel = "";
    let fadeSeconds = 0;

    function setStatus(platform, state, detail) {
        const indicator = indicators[platform];
        clearTimeout(hideStatusTimers.get(platform));
        indicator.dataset.state = state;
        const label = detail || stateLabels[state];
        indicator.textContent = label ? platform + ": " + label : "";
        indicator.hidden = !label;
        window.chrome?.webview?.postMessage("multichat:" + platform + ":" + state);
        if (state === "connected") {
            hideStatusTimers.set(platform, setTimeout(() => { indicator.hidden = true; }, 5500));
        }
    }

    function removeLine(line) {
        clearTimeout(fadeTimers.get(line));
        fadeTimers.delete(line);
        line.remove();
    }

    function addMessage(platform, username, text, color, history = false) {
        if (!username || !text) return;
        const line = document.createElement("div");
        line.className = "line";
        const badge = document.createElement("span");
        badge.className = "platform " + platform.toLowerCase();
        badge.textContent = platform;
        const name = document.createElement("span");
        name.className = "name";
        name.textContent = username + ": ";
        if (/^#[0-9a-f]{6}$/i.test(color || "")) name.style.color = color;
        line.append(badge, name, document.createTextNode(text));
        messages.append(line);
        while (messages.children.length > 120) removeLine(messages.firstElementChild);
        messages.scrollTop = messages.scrollHeight;
        if (fadeSeconds > 0) {
            fadeTimers.set(line, setTimeout(() => {
                line.classList.add("fading");
                fadeTimers.set(line, setTimeout(() => removeLine(line), 600));
            }, fadeSeconds * 1000));
        }
        if (!history) window.chrome?.webview?.postMessage("multichat:message");
    }

    function readTwitchLine(line, ws) {
        if (line.startsWith("PING ")) {
            ws.send("PONG " + line.slice(5));
            return;
        }
        if (/^:\S+ RECONNECT(?:\s|$)/.test(line)) {
            ws.close();
            return;
        }
        if (/^:\S+ 366 /.test(line) && line.includes(" #" + twitchChannel + " ")) {
            attempt = 0;
            setStatus("Twitch", "connected");
            return;
        }
        const message = /^(?:@([^ ]+) )?:([^ !]+)!\S+ PRIVMSG #([a-z0-9_]+) :(.*)$/i.exec(line);
        if (!message || message[3].toLowerCase() !== twitchChannel) return;
        const tags = new Map((message[1] || "").split(";").map(tag => {
            const equals = tag.indexOf("=");
            return equals < 0 ? [tag, ""] : [tag.slice(0, equals), tag.slice(equals + 1)];
        }));
        let text = message[4];
        if (text.startsWith("\u0001ACTION ") && text.endsWith("\u0001")) text = text.slice(8, -1);
        addMessage("Twitch", tags.get("display-name") || message[2], text, tags.get("color"));
    }

    function connectTwitch() {
        const ws = new WebSocket("wss://irc-ws.chat.twitch.tv:443");
        socket = ws;
        setStatus("Twitch", attempt ? "reconnecting" : "connecting");
        const deadline = setTimeout(() => {
            if (socket === ws && indicators.Twitch.dataset.state !== "connected") ws.close();
        }, 15000);
        ws.addEventListener("open", () => {
            const guest = crypto.getRandomValues(new Uint32Array(1))[0];
            for (const line of ["CAP REQ :twitch.tv/tags twitch.tv/commands", "PASS SCHMOOPIIE",
                "NICK justinfan" + guest, "JOIN #" + twitchChannel]) ws.send(line);
        });
        ws.addEventListener("message", event => {
            if (socket !== ws) return;
            for (const line of event.data.split(/[\r\n]+/)) readTwitchLine(line, ws);
        });
        ws.addEventListener("close", () => {
            clearTimeout(deadline);
            if (socket !== ws || !twitchChannel) return;
            setStatus("Twitch", "reconnecting");
            reconnectTimer = setTimeout(connectTwitch, Math.min(30000, 1500 * 2 ** Math.min(attempt++, 5)));
        });
    }

    window.multichat = {
        start(twitch, kick, seconds, twitchEnabled, kickEnabled) {
            clearTimeout(reconnectTimer);
            const previous = socket;
            socket = undefined;
            previous?.close();
            for (const line of Array.from(messages.children)) removeLine(line);
            hint.hidden = Boolean(twitch || kick);
            twitchChannel = twitch;
            attempt = 0;
            fadeSeconds = Number.isInteger(seconds) && seconds > 0 ? seconds : 0;
            if (twitch) connectTwitch();
            else setStatus("Twitch", twitchEnabled ? "waiting" : "disabled");
            setStatus("Kick", kick ? "connecting" : kickEnabled ? "waiting" : "disabled");
        },
        kickStatus(state, detail) {
            setStatus("Kick", state, detail);
        },
        kickMessage(username, text, history) {
            addMessage("Kick", username, text, "", history);
        }
    };

    window.addEventListener("pagehide", () => {
        twitchChannel = "";
        clearTimeout(reconnectTimer);
        socket?.close();
    });
})();
