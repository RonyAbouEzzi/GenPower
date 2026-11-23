(() => {
    const renderedAt = new WeakMap();

    function updateRuntime() {
        const now = performance.now();
        for (const value of document.querySelectorAll('[data-fuel-runtime-seconds]')) {
            if (!renderedAt.has(value)) renderedAt.set(value, now);
            const elapsedSeconds = (now - renderedAt.get(value)) / 1000;
            const minutes = Math.max(0, Math.ceil((Number(value.dataset.fuelRuntimeSeconds) - elapsedSeconds) / 60));
            const duration = `${Math.floor(minutes / 60)} h ${minutes % 60} min`;
            if (value.textContent !== duration) value.textContent = duration;
        }
    }

    updateRuntime();
    window.setInterval(updateRuntime, 1000);
    document.addEventListener('visibilitychange', updateRuntime);
})();
