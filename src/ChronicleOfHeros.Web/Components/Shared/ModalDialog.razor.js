export function setOpen(dialog, open) {
    if (open) {
        // The caller handles Escape so cancellation cannot bypass a pending operation.
        dialog.oncancel = event => event.preventDefault();
        dialog.showModal();
    } else {
        dialog.close();
    }
}
