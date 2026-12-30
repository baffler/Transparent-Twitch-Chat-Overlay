function appendCSS(type, name) {
  $("<link/>", {
    rel: "stylesheet",
    type: "text/css",
    class: `chat_${type}`,
    href: addRandomQueryString(`styles/${type}_${name}.css`),
  }).appendTo("head");
}

const toTitleCase = (phrase) => {
  return phrase
      .toLowerCase()
      .split(' ')
      .map(word => word.charAt(0).toUpperCase() + word.slice(1))
      .join(' ');
};

function loadCustomFont(name) {
  const $chat_container = $("#chat_container");
  const fontName = toTitleCase(name);
  const link = document.createElement('link');
  link.rel = 'stylesheet';
  link.href = `https://fonts.googleapis.com/css?family=${fontName}`;
  document.head.appendChild(link);
  // Some names only work in quotes, like "8bit Wonder". A list of fonts only works without them.
  $chat_container.css("font-family", CSS.supports("font-family", fontName) ? fontName : `"${fontName}"`);
}

function escapeRegExp(string) {
  // Thanks to coolaj86 and Darren Cook (https://stackoverflow.com/a/6969486)
  return string.replace(/[.*+?^${}()|[\]\\]/g, "\\$&");
}

function escapeHtml(message) {
  return message
    .replace(/&/g, "&amp;")
    .replace(/(<)(?!3)/g, "&lt;")
    .replace(/(>)(?!\()/g, "&gt;");
}

let chatProblem = null;

// Keeps a problem on screen until it clears, so a chat that isn't working is never just blank.
function ShowChatProblem(kind, title, details) {
    chatProblem = kind;
    console.error("NativeChat: " + title + ". " + details);

    $("#chat_problem").remove();
    const $problem = $('<div id="chat_problem" class="native-chat-api-notice"></div>');
    $('<div class="native-chat-api-notice-title"></div>').text(title).appendTo($problem);
    $('<div class="native-chat-api-notice-body"></div>').text(details).appendTo($problem);
    $problem.appendTo("body");
}

function ClearChatProblem() {
    if (!chatProblem) return;

    chatProblem = null;
    $("#chat_problem").remove();
}

// Adds a notice to the chat lines, for problems that chat keeps working with.
function ShowChatNotice(title, details) {
    const $notice = $('<div class="chat_line native-chat-api-notice"></div>');
    // Lines fade from the oldest one on, so a line without a time would keep all the others there too.
    $notice.attr("data-time", Date.now());
    $('<div class="native-chat-api-notice-title"></div>').text(title).appendTo($notice);
    $('<div class="native-chat-api-notice-body"></div>').text(details).appendTo($notice);
    Chat.info.lines.push($notice.wrap("<div>").parent().html());
}

let hasShownTwitchApiAuthNotice = false;

function ShowTwitchApiAuthNotice(reason) {
    if (hasShownTwitchApiAuthNotice) {
        return;
    }

    hasShownTwitchApiAuthNotice = true;

    const headline = "Twitch features limited";
    const details = "Chat still works. Connect or refresh Twitch in Settings > Chat to restore badges, colors, bits, and Twitch API features.";

    console.warn("NativeChat: " + details, reason || "");

    if (typeof SendInfoText === "function") {
        SendInfoText(headline + ". " + details);
    }

    if (window.Chat && Chat.info && Array.isArray(Chat.info.lines)) {
        ShowChatNotice(headline, details);
    }
}

const TWITCH_API_FALLBACKS = {
    "/users": function(url) {
        const loginMatch = url.match(/[?&]login=([^&]+)/);
        const idMatch = url.match(/[?&]id=([^&]+)/);
        
        let ivrUrl;
        if (loginMatch) {
            ivrUrl = "https://api.ivr.fi/v2/twitch/user?login=" + loginMatch[1];
        } else if (idMatch) {
            ivrUrl = "https://api.ivr.fi/v2/twitch/user?id=" + idMatch[1];
        } else {
            return null;
        }
        
        return $.getJSON(ivrUrl).then(function(res) {
            // IVR returns an array for bulk queries
            const users = Array.isArray(res) ? res : [res];
            return {
                data: users.filter(u => u && u.id).map(u => ({
                    id: u.id,
                    login: u.login,
                    display_name: u.displayName,
                    profile_image_url: u.logo
                }))
            };
        });
    },

    "/chat/badges/global": function(url) {
        return $.getJSON("https://api.ivr.fi/v2/twitch/badges/global").then(function(res) {
            // Normalize IVR response to match Twitch Helix structure
            return {
                data: res.map(function(badge) {
                    return {
                        set_id: badge.set_id,
                        versions: badge.versions.map(function(v) {
                            return {
                                id: v.id,
                                image_url_4x: v.image_url_4x
                            };
                        })
                    };
                })
            };
        });
    },

    "/chat/badges": function(url) {
        const broadcasterIdMatch = url.match(/[?&]broadcaster_id=([^&]+)/);
        if (!broadcasterIdMatch) return null;
        
        return $.getJSON("https://api.ivr.fi/v2/twitch/badges/channel?id=" + broadcasterIdMatch[1]).then(function(res) {
            return {
                data: res.map(function(badge) {
                    return {
                        set_id: badge.set_id,
                        versions: badge.versions.map(function(v) {
                            return {
                                id: v.id,
                                image_url_4x: v.image_url_4x
                            };
                        })
                    };
                })
            };
        });
    }

    // /chat/color and /bits/cheermotes have no IVR equivalent — will reject gracefully
};

const pendingTwitchApiRequests = new Map();
let lastTwitchApiRequestId = 0;

// Asks the app to make a Twitch API call, so the OAuth token never reaches this page.
// The app only accepts the paths used here. Rejects with { signedIn } when there is no result.
function RequestTwitchApi(path) {
    return $.Deferred(function(def) {
        if (!nativeChatHost) {
            def.reject({ signedIn: false });
            return;
        }

        const id = ++lastTwitchApiRequestId;
        // Chat waits for the first lookup, so never leave it hanging.
        const timeout = setTimeout(() => HandleTwitchApiResult({ id: id, ok: false, signedIn: true }), 15000);

        pendingTwitchApiRequests.set(id, function(result) {
            clearTimeout(timeout);
            if (result.ok) {
                def.resolve(result.data);
            } else {
                def.reject({ signedIn: result.signedIn });
            }
        });

        nativeChatHost.postMessage({ type: "twitchApi", id: id, path: path });
    }).promise();
}

function HandleTwitchApiResult(result) {
    const complete = result && pendingTwitchApiRequests.get(result.id);
    if (!complete) return;

    pendingTwitchApiRequests.delete(result.id);
    complete(result);
}

function TwitchAPI(url) {
    return $.Deferred(function(def) {
        function tryFallback(url, notifyIfNoFallback) {
            // Find a matching fallback by checking if the url starts with any known key
            const fallbackKey = Object.keys(TWITCH_API_FALLBACKS).find(key => url.includes(key));
            if (fallbackKey) {
                console.log("TwitchAPI failed, attempting fallback for: " + url);
                const fallbackPromise = TWITCH_API_FALLBACKS[fallbackKey](url);
                if (fallbackPromise) {
                    fallbackPromise
                        .done(function(res) { def.resolve(res); })
                        .fail(function() { def.reject({ error: "Fallback failed" }); });
                    return;
                }
            }

            if (notifyIfNoFallback) {
                ShowTwitchApiAuthNotice("No Twitch API fallback is available for: " + url);
            }

            def.reject({ error: "No fallback available for: " + url });
        }

        RequestTwitchApi(url)
            .done(function(res) { def.resolve(res); })
            .fail(function(error) {
                if (error.signedIn) {
                    ShowTwitchApiAuthNotice("Twitch API request failed for: " + url);
                }
                tryFallback(url, !error.signedIn);
            });
    }).promise();
}

function GetTwitchUserID(channel) {
    return $.Deferred(function(def) {
        // Helper function to handle the unauthenticated fallback
        function fetchFromIVR() {
            console.log("Twitch user lookup unavailable. IVR fallback: fetching for channel:", JSON.stringify(channel));
            $.getJSON("https://api.ivr.fi/v2/twitch/user?login=" + channel)
                .done(function(res) {
                    console.log("IVR raw response:", JSON.stringify(res));
                    const user = Array.isArray(res) ? res[0] : res;
                    if (user && user.id) {
                        def.resolve({
                            data: [{
                                id: user.id,
                                login: user.login,
                                display_name: user.displayName,
                                profile_image_url: user.logo
                            }]
                        });
                    } else {
                        def.resolve({ data: [] });
                    }
                })
                .fail(function(err) {
                    def.resolve({ error: "Fallback API failed", data: [] });
                });
        }

        RequestTwitchApi("/users?login=" + channel)
            .done(function(res) { def.resolve(res); })
            .fail(fetchFromIVR);
    }).promise();
}

let timeoutID;

function SendInfoText(text) {
  var $infoText = $("#info_text");
  $infoText.css("opacity", "1");
  $infoText.html(text);

  if (timeoutID) {
    clearTimeout(timeoutID);
  }

  timeoutID = setTimeout(function () {
    $infoText.css("opacity", "0");
  }, 5000);
}

function doesStringMatchPattern(stringToTest, info) {
  // Ensure regexPattern is defined and is a RegExp object
  if (info.regex instanceof RegExp) {
    return info.regex.test(stringToTest);
  } else {
    console.error("No valid regex pattern defined in info object.");
    return false;
  }
}

function addRandomQueryString(url) {
  return url + (url.indexOf("?") >= 0 ? "&" : "?") + "v=" + Date.now();
}

function removeRandomQueryString(url) {
  return url.replace(/[?&]v=[^&]+/, "");
}

// Makes the emotes bigger if the message has nothing else.
function markEmoteOnlyMessage($message) {
  // Clone the message content for checking
  const $messageClone = $('<div>').html($message.html());
  
  // Remove all emote images
  const emotes = $messageClone.find('img.emote, img.emoji');
  const emoteCount = emotes.length;
  emotes.remove();
  
  // Check if there's any text content left after removing emotes
  const remainingText = $messageClone.text().trim();
  
  // If no text and we have emotes, this is an emote-only message
  if (remainingText === '' && emoteCount > 0) {
    // Add a class to the message for styling
    $message.addClass('emote-only');
    
    // Find all emotes and add the large class
    $message.find('img.emote, img.emoji').addClass('large-emote');
  }
}

// Puts each zero-width emote in a container with the emote before it. Returns true if there were
// any. fixZeroWidthEmotes has to follow once the message is on the page.
function stackZeroWidthEmotes($message) {
  var hasZeroWidth = false;
  const messageNodes = $message.children();
  messageNodes.each(function (i) {
    if (
      i != 0 &&
      $(this).data("zw") &&
      ($(messageNodes[i - 1]).hasClass("emote") ||
        $(messageNodes[i - 1]).hasClass("emoji"))
    ) {
      hasZeroWidth = true;
      var $container = $("<span></span>");
      $container.addClass("zero-width_container");
      $container.addClass("staging");
      $(this).addClass("zero-width");
      $(this).addClass("staging")
      $(this).before($container);
      $container.append(messageNodes[i - 1], this);
    }
  });
  return hasZeroWidth;
}

async function fixZeroWidthEmotes(messageId) {
  if (!messageId) {
    console.error("[fixZeroWidthEmotes]: No messageId provided.");
    return;
  }

  // Allow 8 attempts to find and process the message
  for (let attempt = 1; attempt <= 8; attempt++) {
    const messageElement = document.querySelector(`div.chat_line[data-id="${messageId}"]`);

    // If the messageElement is found, proceed
    if (messageElement) {
      const containers = Array.from(messageElement.querySelectorAll(".zero-width_container.staging"));

      if (containers.length > 0 || messageElement.querySelectorAll("img.emote, img.emoji").length > 0) {
        let allEmotes = Array.from(messageElement.querySelectorAll("img.emote, img.emoji"));
        let currentSet = [];
        let maxWidth = 0;

        await Promise.all(
          allEmotes.map((img) => {
            return img.complete
              ? Promise.resolve()
              : new Promise((resolve) => {
                  img.onload = img.onerror = resolve;
                });
          })
        );

        allEmotes.forEach((emote, index) => {
          const isZeroWidth = emote.dataset.zw === "true";

          if (!isZeroWidth) {
            // For a normal emote:
            if (currentSet.length > 0) {
              // We have a set we're concluding (zero-width(s) + normal emote)

              // Find or create a container for the group
              let firstContainer = currentSet[0].closest(".zero-width_container");

              if (!firstContainer && currentSet.length === 1 && !currentSet[0].classList.contains('zero-width')) {
                // Special case: if there's only one item in the set and it's a normal emote (no zero-width to pair),
                // skip container creation and keep it as is.
                currentSet = [];
                return; // Nothing to process for single normal emote
              }

              if (!firstContainer) {
                console.error("[fixZeroWidthEmotes]: firstContainer is null for a set, continuing.");
                return;
              }

              // Set the max width by evaluating all emotes in the set
              maxWidth = Math.max(...currentSet.map((e) => e.getBoundingClientRect().width));

              currentSet.forEach((em) => {
                firstContainer.appendChild(em);
              });

              // Set the width of the zero-width container to the widest emote
              firstContainer.style.width = `${maxWidth}px`;

              firstContainer.classList.remove("staging");
              firstContainer.querySelectorAll("img.emote.staging").forEach((em) => {
                em.classList.remove("staging");
              });

              currentSet = [];
            }

            // Start a new set with this normal emote
            currentSet.push(emote);
          } else {
            // For a zero-width emote:
            // If it's an orphan (not immediately preceding a normal emote), handle it separately
            if (index === 0 || !allEmotes[index - 1].dataset.zw === "true") {
              // Check if the zero-width is orphaned (no normal emote before)
              let singleZeroWidth = document.createElement("span");
              singleZeroWidth.classList.add("zero-width_container");
              emote.after(singleZeroWidth);
              singleZeroWidth.appendChild(emote);
            } else {
              // Add zero-width emote to the current set
              currentSet.push(emote);
            }
          }
        });

        // If there's any remaining set, finalize it
        if (currentSet.length > 0) {
          const firstContainer = currentSet[0].closest(".zero-width_container");

          if (!firstContainer) {
            console.error("[fixZeroWidthEmotes]: firstContainer is null for the final set.");
            continue;
          }

          maxWidth = Math.max(...currentSet.map((e) => e.getBoundingClientRect().width));

          currentSet.forEach((em) => {
            firstContainer.appendChild(em);
          });

          firstContainer.style.width = `${maxWidth}px`;

          firstContainer.classList.remove("staging");
          firstContainer.querySelectorAll("img.emote.staging").forEach((em) => {
            em.classList.remove("staging");
          });
        }

        // Remove empty containers at the end
        Array.from(messageElement.querySelectorAll(".zero-width_container")).forEach((container) => {
          if (container.children.length === 0) {
            container.remove();
          }
        });

        // Let the browser render updates
        await new Promise(requestAnimationFrame);
        
        break;  // Break out of retry loop after successful handling
      }
    } else {
      // Wait for 100ms before next attempt
      await new Promise(resolve => setTimeout(resolve, 100));
    }

    if (attempt === 8) {
      console.error(`[fixZeroWidthEmotes]: Message with data-id="${messageId}" not found after 8 attempts.`);
    }
  }
}

// #region Message Pruning

// Messages are removed once all of the message is this many pixels past the edge of the window.
// Closer ones are kept, so that long messages scroll away line by line, and messages come back
// when the window is made smaller and then bigger again.
const PRUNE_DISTANCE = 2000;

const intersectionObserver = new IntersectionObserver((entries) => {
  entries.forEach((entry) => {
    if (!entry.isIntersecting) {
      handleChatLineRemoval(entry.target);
    }
  });
}, {
  root: null,
  rootMargin: `${PRUNE_DISTANCE}px`,
  threshold: 0
});

function startObservingChatContainerForLines() {
  const chatContainer = document.getElementById("chat_container");
  if (chatContainer) {
    const chatObserver = new MutationObserver((mutations) => {
      for (const mutation of mutations) {
        if (mutation.type === "childList") {
          for (const node of mutation.addedNodes) {
            if (node.nodeType === 1 && node.classList.contains("chat_line")) {
              // Wait a bit to ensure the element is fully rendered
              setTimeout(() => {
                // Checked per line, because the settings arrive after the page has loaded
                if (!Chat.info.disablePruning) {
                  intersectionObserver.observe(node);
                }
              }, 100);
            }
          }
        }
      }
    });

    chatObserver.observe(chatContainer, {
      childList: true,
      subtree: true,
    });
  } else {
    console.error('Element with id "chat_container" not found.');
  }
}

function handleChatLineRemoval(chatLine) {
  intersectionObserver.unobserve(chatLine);
  chatLine.remove();

  // Fading looked bad but may reimplement later
  // if (Chat.info.fade) {
  //   $(chatLine).fadeOut(() => {
  //     chatLine.remove();
  //   });
  // } else {
  //   // If fade is not enabled, remove immediately
  //   chatLine.remove();
  // }
}

// Messages fade one at a time, from the oldest one on. The ones past the edge of the window
// would hold up the ones you can see, so those go right away when their time is up.
function removeExpiredLinesOutOfView() {
  const lines = Array.from(document.querySelectorAll(".chat_line"));
  if (Chat.info.invert) lines.reverse();

  for (const line of lines) {
    const age = (Date.now() - line.dataset.time) / 1000;
    if (!(age >= Chat.info.fade)) return;

    const rect = line.getBoundingClientRect();
    if (rect.bottom > 0 && rect.top < window.innerHeight) return;

    handleChatLineRemoval(line);
  }
}

function waitForChatContainerForLines(
  timeout = TIMEOUT_LIMIT,
  interval = POLL_INTERVAL
) {
  const start = Date.now();

  const poll = () => {
    const chatContainer = document.getElementById("chat_container");
    if (chatContainer) {
      startObservingChatContainerForLines();
    } else if (Date.now() - start < timeout) {
      setTimeout(poll, interval);
    } else {
      console.error(
        'Element with id "chat_container" not found within the timeout period.'
      );
    }
  };

  poll();
}

window.addEventListener("load", () => {
  waitForChatContainerForLines();
});

// #endregion Message Pruning
