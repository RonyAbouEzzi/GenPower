/* Plan pictures use browser-loaded HTTPS URLs; no images are downloaded by the server. */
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
    const preview = document.querySelector('[data-plan-image-preview] img[data-plan-image]');
    if (!input || !preview) return;
    let timer;
    const update = () => {
        const value = input.value.trim();
        let url;
        try { url = new URL(value); } catch { }
        if (!value || value.length > 2048 || !url || url.protocol !== 'https:' || url.username || url.password || /[\u0000-\u001f\u007f]/.test(value)) {
            preview.dataset.usingFallback = 'false';
            fallback(preview);
            if (status) status.textContent = value ? 'Enter a full HTTPS image URL to preview it.' : 'The default plan image is shown.';
            return;
        }
        preview.dataset.usingFallback = 'false';
        preview.closest('.plan-image')?.classList.remove('is-placeholder');
        preview.hidden = false;
        preview.src = value;
        if (status) status.textContent = 'Image preview. Save changes to update the plan.';
    };
    const billing = document.querySelector('[data-billing-selector]');
    billing?.addEventListener('change', () => {
        preview.dataset.fallback = preview.dataset.fallback.replace(/(?:generator|residence)-scene\.svg$/,
            billing.value === 'Fixed' ? 'residence-scene.svg' : 'generator-scene.svg');
        if (preview.dataset.usingFallback === 'true') { preview.dataset.usingFallback = 'false'; fallback(preview); }
    });
    input.addEventListener('input', () => { clearTimeout(timer); timer = setTimeout(update, 450); });
    input.addEventListener('change', () => { clearTimeout(timer); update(); });
})();
