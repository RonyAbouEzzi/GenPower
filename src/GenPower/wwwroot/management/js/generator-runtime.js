(() => {
    const renderedAt = new WeakMap();

    function updateRuntime() {
        const now = performance.now();
        for (const value of document.querySelectorAll('[data-fuel-runtime-seconds]')) {
            if (!renderedAt.has(value)) renderedAt.set(value, now);
            const elapsedSeconds = (now - renderedAt.get(value)) / 1000;
            const seconds = Math.max(0, Math.ceil(Number(value.dataset.fuelRuntimeSeconds) - elapsedSeconds));
            const duration = `${Math.floor(seconds / 3600)} h ${Math.floor(seconds / 60) % 60} m ${seconds % 60} s`;
            if (value.textContent !== duration) value.textContent = duration;
        }
    }

    updateRuntime();
    window.setInterval(updateRuntime, 1000);
    document.addEventListener('visibilitychange', updateRuntime);
})();
