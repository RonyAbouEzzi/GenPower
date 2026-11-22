(() => {
    const form = document.querySelector('[data-fuel-order]');
    if (!form) return;

    const generator = form.querySelector('[data-fuel-generator]');
    const map = form.querySelector('[data-location-picker]');
    const latitude = map.querySelector('[data-map-lat]');
    const longitude = map.querySelector('[data-map-lng]');
    const address = form.elements.Address;
    const quantity = form.elements.Quantity;
    const quote = form.querySelector('[data-fuel-quote]');
    const money = new Intl.NumberFormat('en-US', { style: 'currency', currency: 'USD' });
    const scaled = (value, factor) => BigInt(Math.round(Number(value) * factor));

    function quoteDelivery() {
        if (!quote) return;
        let distanceText = '—';
        let feeText = '—';
        let totalText = '—';
        if (latitude.value && longitude.value) {
            const radians = Math.PI / 180;
            const originLat = Number(quote.dataset.lat) * radians;
            const destinationLat = Number(latitude.value) * radians;
            const deltaLng = (Number(longitude.value) - Number(quote.dataset.lng)) * radians;
            const a = Math.sin((destinationLat - originLat) / 2) ** 2
                + Math.cos(originLat) * Math.cos(destinationLat) * Math.sin(deltaLng / 2) ** 2;
            const metres = Math.round(6371008.8 * 2 * Math.asin(Math.sqrt(Math.max(0, Math.min(1, a)))));
            const feeCents = scaled(quote.dataset.base, 100) + (scaled(quote.dataset.km, 100) * BigInt(metres) + 500n) / 1000n;
            distanceText = (metres / 1000).toFixed(3) + ' km';
            feeText = money.format(Number(feeCents) / 100);
            if (quantity.validity.valid && quantity.valueAsNumber > 0) {
                const fuel = scaled(quantity.valueAsNumber, 1000) * scaled(quote.dataset.rate, 10000);
                const totalCents = (fuel + 50000n) / 100000n + feeCents;
                totalText = money.format(Number(totalCents) / 100);
            }
        }
        quote.querySelector('[data-distance]').textContent = distanceText;
        quote.querySelector('[data-fee]').textContent = feeText;
        quote.querySelector('[data-total]').textContent = totalText;
    }

    generator.addEventListener('change', () => {
        const site = generator.selectedOptions[0].dataset;
        address.value = site.address ?? '';
        latitude.value = site.lat ?? '';
        longitude.value = site.lng ?? '';
        quantity.value = site.refill || '1000';
        map.dispatchEvent(new Event('location:prefill'));
        quoteDelivery();
    });
    latitude.addEventListener('change', quoteDelivery);
    quantity.addEventListener('input', quoteDelivery);
    quoteDelivery();
})();
