(() => {
    const form = document.querySelector('[data-fuel-order]');
    if (!form) return;

    const warehouse = form.querySelector('[data-fuel-warehouse]');
    const destination = form.querySelector('[data-fuel-destination]');
    const map = form.querySelector('[data-location-picker]');
    const latitude = map.querySelector('[data-map-lat]');
    const longitude = map.querySelector('[data-map-lng]');
    const address = form.querySelector('[data-warehouse-address]');
    const capacity = form.querySelector('[data-warehouse-capacity]');
    const warehouseVersion = form.elements.WarehouseVersion;
    const quantity = form.elements.Quantity;
    const quote = form.querySelector('[data-fuel-quote]');
    const submit = form.querySelector('button[type="submit"]');
    const money = new Intl.NumberFormat('en-US', { style: 'currency', currency: 'USD' });
    const litres = new Intl.NumberFormat('en-US', { maximumFractionDigits: 3 });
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

    warehouse.addEventListener('change', () => {
        const site = warehouse.selectedOptions[0].dataset;
        const available = Number(site.available ?? 0);
        destination.hidden = !warehouse.value;
        address.textContent = site.address ?? '';
        capacity.textContent = available > 0
            ? litres.format(available) + ' L available to order'
            : 'No space available for a new order.';
        warehouseVersion.value = site.version ?? '0';
        latitude.value = site.lat ?? '';
        longitude.value = site.lng ?? '';
        quantity.max = Math.min(2000000, available);
        quantity.value = available > 0 ? quantity.max : '';
        submit.disabled = !quote || available <= 0;
        map.dispatchEvent(new Event('location:prefill'));
        quoteDelivery();
    });
    latitude.addEventListener('change', quoteDelivery);
    quantity.addEventListener('input', quoteDelivery);
    quoteDelivery();
})();
