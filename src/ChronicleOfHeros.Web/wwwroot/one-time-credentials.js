const oneTimeCredentials = "[data-one-time-credentials]";

// Empty the panels so secrets leave the DOM, but keep them as markers for pageshow.
window.addEventListener("pagehide", () => {
    document.querySelectorAll(oneTimeCredentials).forEach(element => element.replaceChildren());
});

window.addEventListener("pageshow", event => {
    if (event.persisted && document.querySelector(oneTimeCredentials)) {
        window.location.reload();
    }
});
