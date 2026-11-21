(() => {
    function drawCharts() { window.GenPowerUI?.refresh(); }
    function setupBilling() {
        const select = document.querySelector('[data-billing-selector]');
        if (!select) return;
        const update = () => document.querySelectorAll('[data-billing]').forEach(section => {
            const enabled = section.dataset.billing === select.value;
            section.hidden = !enabled;
            section.querySelectorAll('input').forEach(input => input.disabled = !enabled);
        });
        select.addEventListener('change', update);
        update();
    }
    drawCharts();
    setupBilling();
    if (!window.signalR || !document.querySelector('[data-authenticated]')) return;
    const badge = document.querySelector('#live-status');
    const connection = new signalR.HubConnectionBuilder().withUrl('/Management/hubs/updates').withAutomaticReconnect().build();
    let running = false;
    let pending = false;
    let editing = false;
    // Incoming messages must not overwrite unfinished approval reasons or form changes.
    for (const event of ['input', 'change']) {
        document.addEventListener(event, e => {
            if (e.target.closest?.('#live-region form')) editing = true;
        });
    }
    async function refresh(showNotice = true) {
        const current = document.querySelector('#live-region');
        if (!current) return;
        if (current.dataset.live !== 'true' || editing) {
            if (showNotice) document.querySelector('#update-notice')?.classList.add('show');
            return;
        }
        if (running) { pending = true; return; }
        running = true;
        try {
            const response = await fetch(location.href, {
                headers: { 'X-Requested-With': 'XMLHttpRequest' }, cache: 'no-store'
            });
            if (!response.ok) return;
            const doc = new DOMParser().parseFromString(await response.text(), 'text/html');
            const next = doc.querySelector('#live-region');
            if (next && !editing) { current.replaceWith(next); drawCharts(); }
        } catch {
            console.warn('Update temporarily unavailable.');
        } finally {
            running = false;
            // Read once more if an event arrived during the previous fetch.
            if (pending) { pending = false; void refresh(); }
        }
    }
    function connected() {
        badge.textContent = 'Live updates connected';
        badge.classList.add('connected');
    }
    function notifySidebar() { document.dispatchEvent(new Event('genpower:data-changed')); }
    connection.on('dataChanged', () => { notifySidebar(); return refresh(); });
    connection.onreconnecting(() => {
        badge.textContent = 'Reconnecting…';
        badge.classList.remove('connected');
    });
    connection.onreconnected(() => { connected(); notifySidebar(); void refresh(); });
    async function start() {
        try { await connection.start(); connected(); notifySidebar(); await refresh(false); }
        catch { badge.textContent = 'Updates reconnecting…'; setTimeout(start, 5000); }
    }
    connection.onclose(() => { badge.classList.remove('connected'); setTimeout(start, 5000); });
    void start();
})();
