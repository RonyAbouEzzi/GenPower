(() => {
    const upload = document.querySelector('[data-scan-upload]');
    if (!upload || !window.fetch) return;

    const setup = upload.closest('[data-scan-setup]');
    const batch = document.querySelector('[data-scan-batch]');
    const queue = batch.querySelector('.scan-queue');
    const result = batch.querySelector('[data-scan-result]');
    const finish = batch.querySelector('[data-scan-finished]');
    const position = queue.querySelector('[data-scan-position]');
    const filename = queue.querySelector('[data-scan-filename]');
    const progress = queue.querySelector('[data-scan-progress]');
    const status = queue.querySelector('[data-scan-status]');
    const error = queue.querySelector('[data-scan-error]');
    const retry = queue.querySelector('[data-scan-retry]');
    const input = upload.elements.Photo;
    const start = upload.querySelector('[type="submit"]');
    const selection = upload.querySelector('[data-scan-selection]');
    const selectionCount = selection.querySelector('[data-scan-selection-count]');
    const choose = selection.querySelector('[data-scan-choose]');
    const clear = selection.querySelector('[data-scan-clear]');
    const seen = new Map();
    let files = [];
    let period = '';
    let index = 0;
    let confirmed = 0;
    let skipped = 0;
    let busy = false;

    input.multiple = true;
    input.required = false;
    input.hidden = true;
    selection.hidden = false;

    function showSelection() {
        choose.textContent = files.length === 0 ? 'Choose photos' : 'Add photos';
        selectionCount.textContent = files.length === 0 ? 'No photos selected'
            : `${files.length} ${files.length === 1 ? 'photo' : 'photos'} selected`;
        clear.hidden = files.length === 0;
        start.disabled = files.length === 0;
    }

    function setBusy(value) {
        busy = value;
        batch.querySelectorAll('[data-scan-skip], [data-scan-retry], [data-scan-result] button[type="submit"]')
            .forEach(button => { button.disabled = value; });
        result.setAttribute('aria-busy', String(value));
    }

    function showError(message, allowRetry = false) {
        error.textContent = message;
        error.hidden = !message;
        retry.hidden = !allowRetry;
    }

    async function post(form, fields) {
        const response = await fetch(form.action, { method: 'POST', body: fields });
        const json = response.headers.get('content-type')?.includes('application/json');
        if (response.redirected || response.status === 401 || response.status === 403)
            throw new Error('Your sign-in expired or this action is no longer available. Sign in again before retrying.');
        if (!response.ok) {
            const details = json ? await response.json() : null;
            throw new Error(details?.message || (response.status === 413 ? 'This photo is too large. Choose JPEG or PNG up to 5 MB.' : 'This photo could not be processed. Try again or skip it.'));
        }
        return json ? response.json() : response.text();
    }

    function showReview(html) {
        const review = new DOMParser().parseFromString(html, 'text/html').querySelector('[data-scan-review]');
        if (!review) throw new Error('The photo review could not be loaded. Try again.');
        result.replaceChildren(review);
        if (review.dataset.meterId) {
            const first = seen.get(review.dataset.meterId);
            if (first === undefined) seen.set(review.dataset.meterId, index);
            if (first !== undefined && first !== index && !review.querySelector('[data-scan-recorded]'))
                review.querySelector('[data-scan-batch-duplicate]').hidden = false;
        }
        window.GenPowerUI?.refresh();
        review.querySelector('h2')?.focus({ preventScroll: true });
    }

    async function loadPhoto() {
        queue.hidden = false;
        finish.hidden = true;
        position.textContent = `Photo ${index + 1} of ${files.length}`;
        filename.textContent = files[index].name;
        progress.max = files.length;
        progress.value = index;
        status.textContent = 'Reading photo…';
        showError('');
        result.replaceChildren();
        position.focus();
        setBusy(true);
        try {
            const fields = new FormData(upload);
            fields.set('Photo', files[index]);
            fields.set('Period', period);
            fields.set('batch', 'true');
            showReview(await post(upload, fields));
            status.textContent = `${confirmed} confirmed · ${skipped} skipped`;
        } catch (failure) {
            status.textContent = '';
            showError(failure.message, true);
        } finally {
            setBusy(false);
        }
    }

    function advance(saved) {
        if (saved) confirmed++;
        else skipped++;
        files[index++] = null;
        if (index < files.length) {
            void loadPhoto();
            return;
        }
        queue.hidden = true;
        result.replaceChildren();
        finish.hidden = false;
        finish.querySelector('[data-scan-summary]').textContent = `${files.length} reviewed · ${confirmed} confirmed · ${skipped} skipped for ${period}.`;
        const readings = finish.querySelector('[data-scan-readings]');
        const destination = new URL(readings.href);
        destination.searchParams.set('period', period);
        readings.href = destination.href;
        finish.querySelector('h2').focus();
    }

    input.addEventListener('change', () => {
        for (const file of input.files) files.push(file);
        input.value = '';
        showSelection();
    });
    choose.addEventListener('click', () => input.click());
    clear.addEventListener('click', () => {
        files = [];
        showSelection();
        choose.focus();
    });
    upload.addEventListener('submit', event => {
        event.preventDefault();
        if (files.length === 0) return;
        period = upload.elements.Period.value;
        setup.hidden = true;
        batch.hidden = false;
        void loadPhoto();
    });

    batch.addEventListener('click', event => {
        if (busy) return;
        if (event.target.closest('[data-scan-skip]')) advance(false);
        if (event.target.closest('[data-scan-retry]')) void loadPhoto();
        if (event.target.closest('[data-scan-restart]')) {
            files = [];
            index = confirmed = skipped = 0;
            seen.clear();
            showSelection();
            batch.hidden = true;
            setup.hidden = false;
            choose.focus();
        }
    });

    result.addEventListener('submit', async event => {
        const form = event.target;
        if (!form.matches('[data-scan-identify], [data-scan-confirm]')) return;
        event.preventDefault();
        if (busy) return;
        showError('');
        setBusy(true);
        let saved = false;
        try {
            const response = await post(form, new FormData(form));
            saved = form.matches('[data-scan-confirm]') && Boolean(response?.readingId);
            if (!saved) showReview(response);
        } catch (failure) {
            showError(failure.message);
            error.scrollIntoView({ block: 'nearest' });
        } finally {
            setBusy(false);
        }
        if (saved) advance(true);
    });

    showSelection();
})();
