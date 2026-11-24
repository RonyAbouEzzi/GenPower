document.addEventListener('click', async event => {
    const button = event.target.closest('[data-fill-transfer]');
    if (!button) return;

    const form = button.form;
    const generator = form.querySelector('[data-transfer-generator]');
    if (!generator.reportValidity()) return;

    const source = form.querySelector('[data-transfer-source]');
    const quantity = form.querySelector('[data-transfer-litres]');
    const feedback = form.querySelector('[data-transfer-feedback]');
    const generatorId = generator.value;
    const tankPosition = source.value;
    const previousQuantity = quantity.value;
    const url = new URL(button.dataset.fillTransfer, location.href);
    url.searchParams.set('generatorId', generatorId);
    if (tankPosition) url.searchParams.set('tankPosition', tankPosition);

    button.disabled = true;
    feedback.textContent = '';
    try {
        const response = await fetch(url, { cache: 'no-store' });
        if (!response.ok) throw new Error('Transfer limit unavailable');
        const { litres } = await response.json();
        if (!form.isConnected || generator.value !== generatorId || source.value !== tankPosition || quantity.value !== previousQuantity)
            return;
        if (litres < Number(quantity.min)) {
            feedback.textContent = 'No fuel can be transferred with this selection.';
            return;
        }
        quantity.value = String(litres);
        quantity.dispatchEvent(new Event('input', { bubbles: true }));
    } catch {
        feedback.textContent = 'Could not check the current transfer limit. Try again.';
    } finally {
        button.disabled = false;
    }
});
