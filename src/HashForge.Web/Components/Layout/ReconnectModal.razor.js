// Gets the page back to the server after it loses its connection, and shows a small notice meanwhile.
// Blazor is started from here (its script tag has autostart="false") so that it uses this in place of its
// own reconnecting, which cannot try more than once a second and spends its first ten tries in one burst.

const notice = document.getElementById("components-reconnect-modal");
document.getElementById("components-resume-button").addEventListener("click", resume);

// A phone drops the connection whenever the browser goes to the background, and its network is often not
// back until a moment after the page is. So the tries that count are the ones in the first seconds after
// the visitor returns, and they come quickly; after that they ease off.
const quickTryEveryMs = 250;
const quickTriesForMs = 15_000;
const steadyTryEveryMs = 1_000;
const steadyTriesForMs = 60_000;
const patientTryEveryMs = 5_000;

// Nobody is looking, and a phone may be asleep: trying often would only cost battery. A wait is cut short
// the moment the page is looked at again.
const hiddenTryEveryMs = 30_000;

const shownClass = "components-reconnect-show";
const pausedClass = "components-reconnect-paused";
const resumeFailedClass = "components-reconnect-resume-failed";

// True from losing the connection until it is back. There is only ever one run of tries at a time: two
// overlapping attempts to reconnect would each open a connection of their own.
let reconnecting = false;

// When the visitor started waiting: when the connection dropped, or when they came back to the page if later.
let waitingSince = performance.now();
document.addEventListener("visibilitychange", () => {
    if (document.visibilityState === "visible") {
        waitingSince = performance.now();
    }
});

Blazor.start({
    circuit: {
        reconnectionHandler: {
            onConnectionDown(_options, _error, isPause) {
                if (isPause) {
                    // The server set the page aside on purpose; it comes back when the visitor asks.
                    show(pausedClass);
                } else if (!reconnecting) {
                    reconnecting = true;
                    waitingSince = performance.now();
                    show(shownClass);
                    keepTrying();
                }
            },
            onConnectionUp() {
                reconnecting = false;
                hide();
            },
        },
    },
});

// It never gives up: a statistics page left open should pick up again by itself whenever the server is back.
async function keepTrying() {
    for (let tries = 0; reconnecting; tries++) {
        await wait(millisecondsBeforeTry(tries));
        if (!reconnecting) {
            return;
        }

        try {
            // True: back on the page as it was. False: the server answered but no longer has the page, so
            // it is started afresh in place, and only loaded again if even that is refused.
            if (await Blazor.reconnect() || await Blazor.resumeCircuit()) {
                return;
            }

            location.reload();
            return;
        } catch {
            // The server could not be reached. Try again.
        }
    }
}

function millisecondsBeforeTry(previousTries) {
    if (document.visibilityState !== "visible") {
        return hiddenTryEveryMs;
    }

    if (previousTries === 0) {
        return 0;
    }

    const waited = performance.now() - waitingSince;
    if (waited < quickTriesForMs) {
        return quickTryEveryMs;
    }

    return waited < quickTriesForMs + steadyTriesForMs ? steadyTryEveryMs : patientTryEveryMs;
}

/** Waits, but no longer than it takes the visitor to look at the page again. */
function wait(milliseconds) {
    if (milliseconds <= 0) {
        return Promise.resolve();
    }

    return new Promise(resolve => {
        const done = () => {
            clearTimeout(timer);
            document.removeEventListener("visibilitychange", whenLookedAt);
            resolve();
        };
        const whenLookedAt = () => {
            if (document.visibilityState === "visible") {
                done();
            }
        };
        const timer = setTimeout(done, milliseconds);
        document.addEventListener("visibilitychange", whenLookedAt);
    });
}

function show(stateClass) {
    notice.classList.remove(shownClass, pausedClass, resumeFailedClass);
    notice.classList.add(stateClass);

    // Shown without taking over the page, so the figures already there stay readable meanwhile.
    notice.show();
    announce("show");
}

function hide() {
    notice.classList.remove(shownClass, pausedClass, resumeFailedClass);
    notice.close();
    announce("hide");
}

/** Lets anything watching the page, such as a test, follow what the notice is doing. */
function announce(state) {
    notice.dispatchEvent(new CustomEvent("components-reconnect-state-changed", { detail: { state } }));
}

async function resume() {
    try {
        if (!await Blazor.resumeCircuit()) {
            location.reload();
        }
    } catch {
        show(resumeFailedClass);
    }
}
