const hosts = new Map();
let nextHostId = 0;

document.getElementById("components-reconnect-modal")
    ?.addEventListener("components-reconnect-state-changed", event => {
        if (event.detail.state === "show") {
            for (const hostId of hosts.keys()) {
                void unmountHost(hostId).catch(error => {
                    console.error("Unable to dispose a modal dialog host during circuit reconnection.", error);
                });
            }
        }
    });

export async function mountHost() {
    const outlet = document.getElementById("modal-dialog-outlet");
    if (!outlet) {
        throw new Error("The modal dialog outlet is missing.");
    }

    const hostOutlet = document.createElement("div");
    outlet.append(hostOutlet);

    try {
        const host = await Blazor.rootComponents.add(hostOutlet, "modal-dialog-host", {});
        const hostId = ++nextHostId;
        hosts.set(hostId, { host, hostOutlet });
        return hostId;
    } catch (error) {
        hostOutlet.remove();
        throw error;
    }
}

export async function unmountHost(hostId) {
    const mountedHost = hosts.get(hostId);
    if (!mountedHost) {
        return;
    }

    hosts.delete(hostId);
    try {
        await mountedHost.host.dispose();
    } finally {
        mountedHost.hostOutlet.remove();
    }
}
