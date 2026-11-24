(() => {
    const form = document.querySelector('[data-manual-meter-form]');
    if (!form) return;

    const select = form.querySelector('[data-manual-meter-selector]');
    const picker = form.querySelector('[data-search-select-for]').searchSelect;
    const month = form.querySelector('#Period');
    const status = form.querySelector('#manual-meter-status');
    const retry = form.querySelector('[data-meter-retry]');
    const instructions = status.textContent;
    const placeholder = select.options[0];
    let pending;
    let loadedMonth = month.value;

    async function loadMonth() {
        pending?.abort();
        const request = new AbortController();
        pending = request;
        const period = month.value;
        const selected = select.value;
        picker.enable(false);
        retry.hidden = true;
        loadedMonth = '';
        if (!period || !month.validity.valid) {
            select.replaceChildren(placeholder);
            picker.setValue('');
            status.textContent = 'Choose a valid billing month.';
            return;
        }

        status.textContent = 'Loading residents for this billing month…';
        try {
            const url = new URL(form.dataset.manualMeterForm, location.href);
            url.searchParams.set('period', period);
            const response = await fetch(url, { signal: request.signal, cache: 'no-store' });
            if (!response.ok) throw new Error('Could not load meter options.');
            const options = await response.json();
            if (request.signal.aborted) return;

            select.replaceChildren(placeholder);
            for (const meter of options) {
                const option = new Option(`${meter.resident} · ${meter.meterNumber}`, meter.id);
                option.dataset.resident = meter.resident;
                option.dataset.meter = meter.meterNumber;
                option.dataset.previous = meter.previousReading ?? '';
                select.add(option);
            }
            picker.setValue(options.some(meter => meter.id === selected) ? selected : '');
            loadedMonth = period;
            picker.enable(true);
            status.textContent = options.length === 0 ? 'No eligible residents for this billing month.' : instructions;
        } catch {
            if (request.signal.aborted) return;
            select.replaceChildren(placeholder);
            picker.setValue('');
            status.textContent = 'Could not load residents for this billing month.';
            retry.hidden = false;
        }
    }

    if (select.options.length === 1 && month.value) status.textContent = 'No eligible residents for this billing month.';
    month.addEventListener('change', loadMonth);
    retry.addEventListener('click', loadMonth);
    form.addEventListener('submit', event => {
        if (loadedMonth && loadedMonth === month.value) return;
        event.preventDefault();
        month.focus();
    });
})();
