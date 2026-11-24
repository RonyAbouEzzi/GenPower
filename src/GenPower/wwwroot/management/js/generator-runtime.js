(() => {
    const renderedAt = new WeakMap();
    const litresFormat = new Intl.NumberFormat(document.documentElement.lang, { maximumFractionDigits: 3 });

    function show(element, value) {
        if (element && element.textContent !== value) element.textContent = value;
    }

    function updateRuntime() {
        const now = performance.now();
        for (const value of document.querySelectorAll('[data-fuel-runtime-seconds]')) {
            if (!renderedAt.has(value)) renderedAt.set(value, now);
            const elapsedSeconds = (now - renderedAt.get(value)) / 1000;
            const secondsLeft = Math.max(0, Number(value.dataset.fuelRuntimeSeconds) - elapsedSeconds);
            const seconds = Math.ceil(secondsLeft);
            const duration = `${Math.floor(seconds / 3600)} h ${Math.floor(seconds / 60) % 60} m ${seconds % 60} s`;
            const row = value.closest('tr');
            const litres = secondsLeft * Number(row.dataset.fuelHourlyRate) / 3600;
            const capacity = Number(row.dataset.fuelTankLitres);
            const room = Math.floor(Math.max(0, capacity - litres) * 1000) / 1000;

            show(value, duration);
            show(row.querySelector('[data-fuel-litres-left]'), litresFormat.format(litres));
            show(row.querySelector('[data-fuel-refill-room]'), litresFormat.format(room));
            const refuel = row.querySelector('[data-fuel-refuel]');
            if (refuel) refuel.hidden = room <= 0;
        }
    }

    updateRuntime();
    window.setInterval(updateRuntime, 1000);
    document.addEventListener('visibilitychange', updateRuntime);
})();
