(() => {
    "use strict";

    const rowSelector = "[data-index], [data-chat-entry], [data-mid]";
    const messageSelector = ".chat-entry-content, .break-all, .chat-emote-container, span[class*='font-normal']";
    const seen = new Set();
    const chatSelector = "#chatroom-messages, [data-testid='chatroom-messages'], [data-chat-container]";
    const initialLoadMs = 1000;
    const quietPeriodMs = 350;
    const maximumInitialLoadMs = 2500;
    let ready = false;
    let scheduled = false;
    let warmupStartedAt = null;
    let lastInitialRowAt = 0;
    let warmupTimer;

    function textWithEmotes(node) {
        if (node.nodeType === Node.TEXT_NODE) return node.textContent;
        if (node.nodeType !== Node.ELEMENT_NODE) return "";
        if (node.tagName === "IMG") return node.alt || node.title || "";
        return Array.from(node.childNodes, textWithEmotes).join("");
    }

    function readRows() {
        scheduled = false;
        const chat = document.querySelector(chatSelector);
        if (!chat) return;
        const rows = chat.querySelectorAll(rowSelector);
        const pending = [];
        for (const row of rows) {
            const nested = row.querySelector("[data-chat-entry], [data-mid]");
            if (nested && nested !== row) continue;
            const author = row.querySelector(".chat-entry-username, button.inline.font-bold[data-prevent-expand], button.font-bold.inline");
            const name = author?.textContent.trim();
            if (!name) continue;
            const body = Array.from(row.querySelectorAll(messageSelector)).find(node =>
                !node.closest("button, .chat-message-identity, .seventv-badge-list") &&
                (node.compareDocumentPosition(author) & Node.DOCUMENT_POSITION_PRECEDING) &&
                textWithEmotes(node).trim());
            const text = body && textWithEmotes(body).trim();
            if (!text) continue;
            const uid = row.getAttribute("data-mid") || row.getAttribute("data-chat-entry") || "";
            const index = row.closest("[data-index]")?.getAttribute("data-index") || "";
            const key = uid && uid !== "true" ? uid : JSON.stringify([index, name, text]);
            if (seen.has(key)) continue;
            seen.add(key);
            pending.push({ type: "message", username: name.slice(0, 100),
                text: text.slice(0, 2500) });
        }
        if (seen.size > 1200) {
            for (const key of seen) {
                if (seen.size <= 900) break;
                seen.delete(key);
            }
        }
        if (!ready) {
            // The Kick popout mounts before it fills in recent messages. Treat
            // all rows during the initial load as already seen, without emitting them.
            const now = performance.now();
            warmupStartedAt ??= now;
            if (pending.length) lastInitialRowAt = now;
            const readyAt = Math.min(warmupStartedAt + maximumInitialLoadMs,
                Math.max(warmupStartedAt + initialLoadMs, lastInitialRowAt + quietPeriodMs));
            clearTimeout(warmupTimer);
            if (now < readyAt) {
                warmupTimer = setTimeout(readRows, readyAt - now);
                return;
            }

            ready = true;
            window.chrome.webview.postMessage({ type: "ready" });
            return;
        }

        for (const message of pending.slice(-35)) window.chrome.webview.postMessage(message);
    }

    function scheduleRead() {
        if (scheduled) return;
        scheduled = true;
        setTimeout(readRows, 80);
    }

    const start = () => {
        new MutationObserver(scheduleRead).observe(document.body, { childList: true, subtree: true, characterData: true });
        readRows();
    };
    if (document.body) start();
    else document.addEventListener("DOMContentLoaded", start, { once: true });
})();
