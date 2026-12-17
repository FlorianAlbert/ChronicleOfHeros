export function setOpen(dialog, open) {
    // Consecutive requests can reuse an open frame; reopen it to apply the new autofocus.
    dialog.close();
    if (open) {
        // The caller handles Escape so cancellation cannot bypass a pending operation.
        dialog.oncancel = event => event.preventDefault();
        dialog.showModal();
    }
}
