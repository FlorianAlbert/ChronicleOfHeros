window.addEventListener("pagehide", () => {
    document.querySelectorAll("[data-one-time-credentials]").forEach(element => element.remove());
});

window.addEventListener("pageshow", event => {
    if (event.persisted && document.querySelector(".account-creation-page")) {
        window.location.reload();
    }
});
