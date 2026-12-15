const oneTimeCredentials = "[data-one-time-credentials]";

document.addEventListener("click", async event => {
    const button = event.target.closest("[data-copy-credential]");
    const panel = button?.closest(oneTimeCredentials);
    if (!panel) {
        return;
    }

    const credential = panel.querySelector(button.dataset.copyCredential);
    const status = panel.querySelector("[data-copy-status]");
    status.textContent = "";
    if (!navigator.clipboard) {
        status.textContent = status.dataset.copyFailed;
        return;
    }

    // Keep the clipboard write in the original browser gesture, without a circuit round trip.
    await navigator.clipboard.writeText(credential.textContent).then(
        () => { status.textContent = status.dataset.copied; },
        () => { status.textContent = status.dataset.copyFailed; });
});

// Empty the panels so secrets leave the DOM, but keep them as markers for pageshow.
window.addEventListener("pagehide", () => {
    document.querySelectorAll(oneTimeCredentials).forEach(element => element.replaceChildren());
});

window.addEventListener("pageshow", event => {
    if (event.persisted && document.querySelector(oneTimeCredentials)) {
        window.location.reload();
    }
});
