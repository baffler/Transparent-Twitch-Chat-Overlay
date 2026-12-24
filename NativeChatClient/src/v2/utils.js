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
  $chat_container.css("font-family", fontName);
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

let hasShownTwitchApiAuthNotice = false;

function ShowTwitchApiAuthNotice(reason) {
    if (hasShownTwitchApiAuthNotice) {
        return;
    }

    hasShownTwitchApiAuthNotice = true;

    const headline = "Twitch features limited";
    const details = "Chat still works. Connect or refresh Twitch in Settings > Connections to restore badges, colors, bits, and Twitch API features.";

    console.warn("NativeChat: " + details, reason || "");

    if (typeof SendInfoText === "function") {
        SendInfoText(headline + ". " + details);
    }

    if (window.Chat && Chat.info && Array.isArray(Chat.info.lines)) {
        const $notice = $('<div class="chat_line native-chat-api-notice"></div>');
        $('<div class="native-chat-api-notice-title"></div>').text(headline).appendTo($notice);
        $('<div class="native-chat-api-notice-body"></div>').text(details).appendTo($notice);
        Chat.info.lines.push($notice.wrap("<div>").parent().html());
    }
}

function TwitchOAuth(credentials) {
    return $.ajax({
        type: "GET",
        url: "https://id.twitch.tv/oauth2/validate",
        dataType: "json",
        headers: {'Authorization': 'Bearer ' + credentials.token},
        success : function(result) {
            //set your variable to the result
            console.log('NativeChat: helix json aquired user_id');
            // console.log(url)
            // console.log(result)
        },
        error : function(result) {
            ShowTwitchApiAuthNotice("Twitch OAuth validation failed.");
        }
    });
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

function TwitchAPI(url, credentials) {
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

        if (credentials && credentials.token && credentials.token !== "") {
            $.ajax({
                type: "GET",
                url: "https://api.twitch.tv/helix" + url,
                dataType: "json",
                headers: {
                    'Authorization': 'Bearer ' + credentials.token,
                    'Client-Id': credentials.clientId
                },
                success: function(res) {
                    console.log('NativeChat: GET ' + url);
                    def.resolve(res);
                },
                error: function(err) {
                    console.log(err);
                    ShowTwitchApiAuthNotice("Twitch API request failed for: " + url);
                    tryFallback(url, false);
                }
            });
        } else {
            tryFallback(url, true);
        }
    }).promise();
}

function GetTwitchUserID(channel, credentials) {
    return $.Deferred(function(def) {
        // Helper function to handle the unauthenticated fallback
        function fetchFromIVR() {
			console.log("No valid Twitch credentials found. IVR fallback: fetching for channel:", JSON.stringify(channel));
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
                            }],
                            client_id: credentials ? credentials.clientId : null
                        });
                    } else {
                        def.resolve({ error: "User not found via fallback API", data: [] });
                    }
                })
                .fail(function(err) {
                    def.resolve({ error: "Fallback API failed", data: [] });
                });
        }

        // Check if we actually have a token to use the official API
        if (credentials && credentials.token && credentials.token !== "") {
            $.ajax({
                url: "https://api.twitch.tv/helix/users?login=" + channel,
                type: "GET",
                headers: {
                    "Client-ID": credentials.clientId,
                    "Authorization": "Bearer " + credentials.token
                },
                success: function(res) {
                    // Inject the client_id into the response so script.js can use it
                    res.client_id = credentials.clientId;
                    def.resolve(res);
                },
                error: function(err) {
                    // If the official API fails (e.g., the user's token expired), use the fallback
                    fetchFromIVR();
                }
            });
        } else {
            // If no token was provided at all, skip straight to the fallback
            fetchFromIVR();
        }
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

const intersectionObserver = new IntersectionObserver((entries) => {
  entries.forEach((entry) => {
    const elementRect = entry.target.getBoundingClientRect();

    if (elementRect.top < 0 || elementRect.top >= window.innerHeight - elementRect.height) {
      handleChatLineRemoval(entry.target);
    }
  });
}, {
  root: null,
  rootMargin: '0px',
  threshold: [0, 1]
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
                intersectionObserver.observe(node);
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
  if (!Chat.info.disablePruning) {
    waitForChatContainerForLines();
  }
});

// #endregion Message Pruning
