(() => {
    const nav = document.querySelector('[data-sidebar-notifications]');
    if (!nav) return;

    const badges = [...nav.querySelectorAll('[data-notification-section]')];
    const sections = badges.map(badge => badge.dataset.notificationSection).filter(section => section !== 'overview');
    const active = nav.dataset.notificationList === 'true'
        ? nav.querySelector('[aria-current="page"] [data-notification-section]')?.dataset.notificationSection
        : null;
    const storageKey = 'genpower-sidebar-seen:' + nav.dataset.notificationAccount;
    const seen = new Map();
    let opening = true;
    let loading = false;
    let queued = false;

    function readSeen() {
        try {
            const stored = JSON.parse(localStorage.getItem(storageKey) || '{}');
            for (const section of sections) {
                const previous = stored?.[section];
                if (Number.isSafeInteger(previous) && previous > (seen.get(section) ?? -1)) seen.set(section, previous);
            }
        } catch { /* The current page can track seen dates if storage is unavailable. */ }
    }

    async function refresh() {
        if (document.hidden) return;
        if (loading) { queued = true; return; }
        loading = true;
        try {
            readSeen();
            const url = new URL(nav.dataset.sidebarNotifications, location.href);
            for (const [section, timestamp] of seen) url.searchParams.set(`seen[${section}]`, timestamp);
            if (opening && active && active !== 'overview') url.searchParams.set('viewing', active);
            const response = await fetch(url, { cache: 'no-store' });
            if (!response.ok || response.redirected) return;
            const { asOf, counts, markers } = await response.json();
            if (!Number.isSafeInteger(asOf) || !counts) return;

            readSeen();
            let changed = false;
            for (const section of sections) {
                const latest = markers?.[section] ?? asOf;
                if ((!seen.has(section) || opening && active === section) && (seen.get(section) ?? -1) < latest) {
                    seen.set(section, latest);
                    changed = true;
                }
            }
            if (changed) {
                try { localStorage.setItem(storageKey, JSON.stringify(Object.fromEntries(seen))); } catch { }
            }
            opening = false;
            for (const badge of badges) {
                const count = counts[badge.dataset.notificationSection];
                badge.hidden = !Number.isSafeInteger(count) || count <= 0;
                if (badge.hidden) continue;
                badge.querySelector('[data-notification-count]').textContent = count.toLocaleString();
                badge.querySelector('[data-notification-label]').textContent = count === 1 ? ' notification' : ' notifications';
            }
        } catch { /* Keep the last successful counts during a connection interruption. */ }
        finally {
            loading = false;
            if (queued) { queued = false; void refresh(); }
        }
    }

    document.addEventListener('genpower:data-changed', refresh);
    document.addEventListener('visibilitychange', refresh);
    window.addEventListener('storage', event => { if (event.key === storageKey) void refresh(); });
    window.addEventListener('pageshow', event => { if (event.persisted) { opening = true; void refresh(); } });
    window.setInterval(refresh, 30000);
    void refresh();
})();
