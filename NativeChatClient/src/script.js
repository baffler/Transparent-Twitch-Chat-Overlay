// The Appearance page of the app's settings window. AppearanceSettingsPage.xaml.cs defines window.appSettings
// before the page loads, and reads the result with getSettingsData() when the user saves.
// The name lists (fonts, sizes, ...) come from v2/settings.js, and the preview loads the chat's own style files.

// The defaults of jChatConfig in the app, for settings saved before one of these existed
const defaults = {
    channel: null, showBots: false, hideCommands: false, regex: "", blockedUsers: "",
    size: 1, font: "0", shadow: 0, stroke: 0, weight: 4, height: 3, emoteScale: 1, scale: 1, fade: 360,
    hideBadges: false, hidePaints: false, readable: false, hideColon: false,
    showPronouns: false, pronounColorMode: "default",
    pronounSingleColor1: "#a8edea", pronounSingleColor2: "#fed6e3", pronounCustomColors: "{}",
    animate: false, invert: false, bigSoloEmotes: false, smallCaps: false,
    center: false, sms: false, messageImage: "",
    disableSync: false, disablePruning: false
};

// A control only writes its own setting. Everything the user doesn't touch, and everything this page
// doesn't show, goes back to the app exactly as it came in.
const settings = { ...defaults, ...window.appSettings };

function getSettingsData() {
    // The app doesn't save when it gets nothing, so a page without settings can't overwrite the saved ones
    return window.appSettings ? JSON.stringify(settings) : null;
}

const byId = (id) => document.getElementById(id);
const previewBox = byId("preview_box");
const chat = byId("chat_container");
const chatLines = [...chat.children];

// --- Controls ---

const pronounTypes = {
    hehim: ["He/Him", "#4facfe", "#00f2fe"],
    sheher: ["She/Her", "#ff9a9e", "#fecfef"],
    theythem: ["They/Them", "#a8edea", "#fed6e3"],
    shethem: ["She/They", "#ff9a9e", "#fee140"],
    hethem: ["He/They", "#4facfe", "#fed6e3"],
    heshe: ["He/She", "#4facfe", "#ff9a9e"],
    xexem: ["Xe/Xem", "#a8caba", "#8a74ae"],
    faefaer: ["Fae/Faer", "#667eea", "#9f5edf"],
    vever: ["Ve/Ver", "#ffeef1", "#f093fb"],
    aeaer: ["Ae/Aer", "#7cc2ff", "#00f2fe"],
    ziehir: ["Zie/Hir", "#43e97b", "#38f9d7"],
    perper: ["Per/Per", "#fa709a", "#fee140"],
    eem: ["E/Em", "#667eea", "#9d64d6"],
    itits: ["It/Its", "#f093fb", "#f5576c"]
};

let customColors = {};
try {
    customColors = JSON.parse(settings.pronounCustomColors) || {};
} catch (e) {
    console.warn("Ignoring unreadable custom pronoun colors:", e);
}

// Version 1.0.8 and older saved null for colors that weren't in use, and the chat can't draw those
byId("pronoun_mode").addEventListener("input", () => {
    for (const key of ["pronounSingleColor1", "pronounSingleColor2", "pronounCustomColors"]) {
        settings[key] ??= defaults[key];
    }
});

// Color inputs only take #rrggbb
const toHex = (color) => tinycolor(color).toHexString();

for (const input of document.querySelectorAll("[data-setting]")) {
    const key = input.dataset.setting;
    const inverted = "inverted" in input.dataset;
    const value = settings[key] ?? defaults[key];

    if (input.type === "checkbox") {
        input.checked = value !== inverted;
    } else {
        input.value = input.type === "color" ? toHex(value) : value;
        // The chat also takes numbers that aren't in the list, so show them instead of nothing
        if (input.selectedIndex === -1) input.add(new Option(value, value, true, true));
    }

    input.addEventListener("input", () => {
        if (input.type === "checkbox") settings[key] = input.checked !== inverted;
        else settings[key] = typeof defaults[key] === "number" ? Number(input.value) : input.value;
    });
    // Links are only loaded once they are complete
    input.addEventListener(input.type === "text" ? "change" : "input", update);
}

// Built-in fonts are saved as their number in the list, custom fonts as their name
const isBuiltInFont = (font) => /^\d+$/.test(font) && Number(font) < fonts.length;

function setUpFont() {
    const list = byId("font");
    const name = byId("font_name");
    list.value = isBuiltInFont(settings.font) ? settings.font : "custom";
    name.value = list.value === "custom" ? settings.font : "";

    const store = () => {
        settings.font = list.value === "custom" ? name.value.trim() || defaults.font : list.value;
    };
    list.addEventListener("input", () => { store(); update(); });
    name.addEventListener("input", store);
    name.addEventListener("change", update);
}

// Fading is off when the saved time is 0
function setUpFade() {
    const on = byId("fade_on");
    const seconds = byId("fade_seconds");
    on.checked = settings.fade > 0;
    seconds.value = on.checked ? settings.fade : 60;

    const store = () => {
        const time = Math.floor(seconds.value);
        if (!on.checked) settings.fade = 0;
        else if (time >= 1) settings.fade = Math.min(time, 99999);
    };
    on.addEventListener("input", () => { store(); update(); });
    seconds.addEventListener("input", store);
    // Puts the last usable time back when the box was left empty or wrong
    seconds.addEventListener("change", () => { seconds.value = settings.fade; });
}

function setUpTheme() {
    const list = byId("theme");
    list.value = currentTheme();
    list.addEventListener("input", () => {
        settings.center = list.value === "center";
        settings.sms = list.value === "sms";
        update();
    });
}

function setUpPronounColors() {
    byId("pronoun_single_reset").addEventListener("click", () => {
        for (const key of ["pronounSingleColor1", "pronounSingleColor2"]) {
            settings[key] = defaults[key];
            document.querySelector(`[data-setting="${key}"]`).value = defaults[key];
        }
        update();
    });

    const store = () => {
        settings.pronounCustomColors = JSON.stringify(customColors);
        update();
    };

    for (const [type, [name, color1, color2]] of Object.entries(pronounTypes)) {
        const row = document.createElement("div");
        row.className = "row";
        row.innerHTML = `<span><span class="pronoun ${type}">${name}</span></span>
            <input type="color" aria-label="${name}, first color">
            <input type="color" aria-label="${name}, second color">
            <button type="button" aria-label="Reset ${name} colors">Reset</button>`;
        byId("pronoun_list").append(row);

        const inputs = row.querySelectorAll("input");
        const show = () => {
            inputs[0].value = toHex(customColors[type]?.color1 || color1);
            inputs[1].value = toHex(customColors[type]?.color2 || color2);
        };
        show();
        inputs.forEach((input, index) => input.addEventListener("input", () => {
            customColors[type] = { color1, color2, ...customColors[type], [`color${index + 1}`]: input.value };
            store();
        }));
        row.querySelector("button").addEventListener("click", () => {
            delete customColors[type];
            show();
            store();
        });
    }
}

byId("light_background").addEventListener("click", (event) => {
    event.target.setAttribute("aria-pressed", previewBox.classList.toggle("light"));
});

// Shows the rows that matter for the current settings, then the preview
function update() {
    const theme = currentTheme();
    for (const row of document.querySelectorAll("[data-unused-in]")) {
        const unused = theme !== "" && row.dataset.unusedIn.includes(theme);
        row.classList.toggle("unused", unused);
        row.querySelector("select, input").disabled = unused;
    }

    byId("font_name_row").hidden = byId("font").value !== "custom";
    byId("fade_time").hidden = !byId("fade_on").checked;
    byId("message_image_row").hidden = theme !== "sms";
    byId("pronoun_mode_row").hidden = !settings.showPronouns;
    byId("pronoun_single_row").hidden = !settings.showPronouns || settings.pronounColorMode !== "single";
    byId("pronoun_list").hidden = !settings.showPronouns || settings.pronounColorMode !== "custom";

    updatePreview(theme);
}

// --- Preview. Follows Chat.load and Chat.write in v2/script.js ---

function currentTheme() {
    return settings.center ? "center" : settings.sms ? "sms" : "";
}

function updatePreview(theme) {
    const sms = theme === "sms";
    const size = sizes[settings.size - 1];
    const stroke = sms ? 0 : settings.stroke;
    const shadow = sms ? 0 : settings.shadow;
    const invert = !theme && settings.invert;
    const builtInFont = isBuiltInFont(settings.font);

    setPreviewStyles([
        builtInFont && `font_${fonts[settings.font]}`,
        theme && `variant_${theme}`,
        `size_${size}`,
        settings.emoteScale > 1 && `emoteScale_${size}_${settings.emoteScale}`,
        `height_${heights[settings.height]}`,
        stroke > 0 && `stroke_${strokes[stroke - 1]}`,
        settings.weight < 100 && `weight_${weights[settings.weight - 1]}`,
        shadow > 0 && `shadow_${shadows[shadow - 1]}`,
        settings.smallCaps && "variant_SmallCaps",
        invert && "variant_invert"
    ].filter(Boolean));

    chat.style.fontFamily = builtInFont ? "" : loadCustomFont(settings.font);
    chat.style.fontWeight = settings.weight >= 100 ? settings.weight : "";
    chat.style.setProperty("--scale", settings.scale);
    // The chat puts the outline of names on each name. One space means no outline.
    chat.style.setProperty("--outline", "drop-shadow(#000 0px 0px 0.5px) ".repeat([0, 9, 12][stroke]) || " ");

    const lines = invert ? [...chatLines].reverse() : chatLines;
    if (chat.firstElementChild !== lines[0]) chat.append(...lines);
    // Plays once when it's turned on, on the newest message
    chatLines.at(-1).classList.toggle("animate", !theme && settings.animate);

    const images = (settings.messageImage || "").split(",");
    chatLines.forEach((line, index) => updatePreviewLine(line, theme, images[index % images.length]));
    document.querySelectorAll(".pronoun").forEach(updatePronoun);
}

function updatePreviewLine(line, theme, imageUrl) {
    const sms = theme === "sms";
    const user = line.querySelector(".user_info");
    const nick = line.querySelector(".nick");
    const message = line.querySelector(".message");
    const color = settings.readable ? readableColor(line.dataset.color) : line.dataset.color;
    const hideColon = !theme && settings.hideColon;

    line.querySelectorAll(".badge").forEach((badge) => { badge.hidden = settings.hideBadges; });
    nick.style.color = color;
    nick.style.paddingRight = theme === "center" ? "0.5em" : "";
    if (nick.matches(".paint")) nick.classList.toggle("nopaint", sms || settings.hidePaints);
    nick.classList.toggle("colon", hideColon);

    const colon = user.lastElementChild;
    colon.style.color = color;
    colon.hidden = hideColon;

    if (message.matches(".emotes-only")) {
        message.classList.toggle("emote-only", settings.bigSoloEmotes);
        message.querySelectorAll(".emote").forEach((emote) => emote.classList.toggle("large-emote", settings.bigSoloEmotes));
    }

    const [dark, light] = sms ? smsColors(color) : ["", ""];
    user.style.backgroundColor = dark;
    message.style.backgroundColor = light;
    message.style.setProperty("--arrow-color", light);

    const image = message.querySelector(".message-image");
    image.hidden = !sms || !imageUrl;
    if (!image.hidden) image.src = imageUrl;
}

function updatePronoun(pronoun) {
    const type = pronoun.classList[1];
    let [, color1, color2] = pronounTypes[type];
    if (settings.pronounColorMode === "single") {
        [color1, color2] = [settings.pronounSingleColor1, settings.pronounSingleColor2];
    } else if (settings.pronounColorMode === "custom" && customColors[type]?.color1 && customColors[type].color2) {
        ({ color1, color2 } = customColors[type]);
    }
    pronoun.style.background = `linear-gradient(135deg, ${color1} 0%, ${color2} 100%)`;
    if (chat.contains(pronoun)) pronoun.hidden = !settings.showPronouns;
}

// Same as Chat.getUserColor
function readableColor(name) {
    const color = tinycolor(name);
    while (!tinycolor.isReadable("#18181b", color, {})) color.lighten(5);
    return color.toString();
}

// Same as Chat.applySMSTheme: a name color that white text can be read on, and a light one for the bubble
function smsColors(name) {
    const dark = tinycolor(name);
    while (!tinycolor.isReadable("#ffffff", dark, {})) dark.darken(5);
    const light = tinycolor(name).toHsl();
    light.s = light.s < 0.1 ? 0 : 0.5;
    light.l = 0.9;
    return [dark.toString(), tinycolor(light).toString()];
}

// Same as loadCustomFont in v2/utils.js
function loadCustomFont(name) {
    const fontName = String(name).toLowerCase().replace(/(^| )\S/g, (letter) => letter.toUpperCase());
    let link = byId("google_font");
    if (!link) {
        link = document.createElement("link");
        link.id = "google_font";
        link.rel = "stylesheet";
    }
    if (link.dataset.font !== fontName) {
        link.dataset.font = fontName;
        link.href = `https://fonts.googleapis.com/css?family=${encodeURIComponent(fontName)}`;
        document.head.append(link);
    }
    return CSS.supports("font-family", fontName) ? fontName : `"${fontName}"`;
}

const styleLinks = new Map();
let wantedStyles = [];

async function setPreviewStyles(files) {
    wantedStyles = files;
    const loading = files.filter((file) => !styleLinks.has(file)).map((file) => new Promise((done) => {
        const link = document.createElement("link");
        link.rel = "stylesheet";
        // The app opens this page with a new ?v= each time, so an updated file isn't taken from the cache
        link.href = `v2/styles/${file}.css${location.search}`;
        link.onload = link.onerror = done;
        styleLinks.set(file, link);
        document.head.append(link);
    }));

    // The old files go once the new ones are in, so the preview never shows without styles
    await Promise.all(loading);
    for (const [file, link] of styleLinks) {
        if (!wantedStyles.includes(file)) {
            link.remove();
            styleLinks.delete(file);
        }
    }
}

setUpFont();
setUpFade();
setUpTheme();
setUpPronounColors();
update();
