// The CHECK24 dialog is a native <dialog> opened with showModal(): the browser makes the page behind it inert, keeps
// Tab inside and closes it on Escape. This module only opens and closes it, moves the focus to the heading when it
// opens and back to the element that opened it (the "Tarife vergleichen" button) when it closes, and tells Blazor
// that it closed, however that happened (Escape, "Abbrechen", the link).
const openers = new WeakMap();

export function open(dialog, headingId, dotNet) {
    if (!(dialog instanceof HTMLDialogElement) || dialog.open) {
        return;
    }

    openers.set(dialog, document.activeElement);
    dialog.addEventListener("close", () => {
        const opener = openers.get(dialog);
        openers.delete(dialog);
        if (opener instanceof HTMLElement && opener.isConnected) {
            opener.focus();
        }

        dotNet.invokeMethodAsync("OnDialogClosed").catch(() => {
            // The component is gone with the page: nothing to tell.
        });
    }, { once: true });

    dialog.showModal();
    document.getElementById(headingId)?.focus();
}

export function close(dialog) {
    if (dialog instanceof HTMLDialogElement && dialog.open) {
        dialog.close();
    }
}
