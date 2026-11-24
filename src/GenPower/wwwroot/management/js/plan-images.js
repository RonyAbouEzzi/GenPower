(() => {
    const status = document.querySelector('[data-plan-image-status]');
    function fallback(image) {
        if (image.dataset.usingFallback === 'true') {
            if (image.complete && image.naturalWidth === 0) image.hidden = true;
            return;
        }
        image.dataset.usingFallback = 'true';
        image.closest('.plan-image')?.classList.add('is-placeholder');
        image.hidden = false;
        image.src = image.dataset.fallback;
        if (status) status.textContent = 'The image could not be loaded. The default image is shown.';
    }
    document.addEventListener('error', event => {
        if (event.target?.matches?.('img[data-plan-image]')) fallback(event.target);
    }, true);
    document.querySelectorAll('img[data-plan-image]').forEach(image => {
        if (image.complete && image.naturalWidth === 0) fallback(image);
    });
    const input = document.querySelector('[data-plan-image-url]');
    const container = document.querySelector('[data-plan-image-preview]');
    const preview = container?.querySelector('img[data-plan-image]');
    if (!input || !preview) return;
    const files = [...document.querySelectorAll('.plan-file-button input')];
    const remove = document.getElementById('RemoveImage');
    let timer;
    let localUrl;

    function showImage(source, message) {
        preview.dataset.usingFallback = 'false';
        if (source) {
            preview.closest('.plan-image').classList.remove('is-placeholder');
            preview.hidden = false;
            if (preview.getAttribute('src') !== source) preview.src = source;
        } else {
            fallback(preview);
        }
        status.textContent = message;
    }

    function update() {
        if (localUrl) URL.revokeObjectURL(localUrl);
        localUrl = undefined;
        const file = files.map(field => field.files[0]).find(Boolean);
        if (file) {
            if (file.size > 5 * 1024 * 1024) {
                showImage(null, 'The image must be 5 MB or smaller.');
                return;
            }
            localUrl = URL.createObjectURL(file);
            showImage(localUrl, file.name);
            return;
        }
        if (remove?.checked) {
            showImage(null, 'The default plan image is shown.');
            return;
        }
        const value = input.value.trim();
        if (!value) {
            const saved = container.dataset.savedImage;
            showImage(saved, saved ? 'Current plan image.' : 'The default plan image is shown.');
            return;
        }
        let url;
        try { url = new URL(value); } catch { }
        if (value.length > 2048 || !url || url.protocol !== 'https:' || url.username || url.password || /[\u0000-\u001f\u007f]/.test(value)) {
            showImage(null, 'Enter a full HTTPS image URL to preview it.');
            return;
        }
        showImage(value, 'Image link preview.');
    }

    const billing = document.querySelector('[data-billing-selector]');
    billing?.addEventListener('change', () => {
        preview.dataset.fallback = preview.dataset.fallback.replace(/(?:generator|residence)-scene\.svg$/,
            billing.value === 'Fixed' ? 'residence-scene.svg' : 'generator-scene.svg');
        if (preview.dataset.usingFallback === 'true') { preview.dataset.usingFallback = 'false'; fallback(preview); }
    });
    for (const field of files) field.addEventListener('change', () => {
        if (field.files.length) {
            for (const other of files) if (other !== field) other.value = '';
            if (remove) remove.checked = false;
        }
        update();
    });
    remove?.addEventListener('change', () => {
        if (remove.checked) for (const field of files) field.value = '';
        update();
    });
    input.addEventListener('input', () => { clearTimeout(timer); timer = setTimeout(update, 450); });
    input.addEventListener('change', () => { clearTimeout(timer); update(); });
})();
