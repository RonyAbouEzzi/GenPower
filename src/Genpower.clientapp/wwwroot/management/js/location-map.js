/* Interactive presentation only. Both servers revalidate coordinates, coverage and location locks. */
(() => {
    function initialize(root) {
        if (root.dataset.mapInitialized || !window.L) return;
        root.dataset.mapInitialized = 'true';
        const canvas = root.querySelector('[data-map-canvas]');
        const latitude = root.querySelector('[data-map-lat]');
        const longitude = root.querySelector('[data-map-lng]');
        const radius = root.querySelector('[data-map-radius]');
        const status = root.querySelector('[data-map-status]');
        const locked = root.dataset.mapLocked === 'true';
        const valid = () => latitude.value !== '' && longitude.value !== '' && Number.isFinite(+latitude.value) && Number.isFinite(+longitude.value) && Math.abs(+latitude.value) <= 90 && Math.abs(+longitude.value) <= 180;
        const map = L.map(canvas, { scrollWheelZoom: false }).setView(valid() ? [+latitude.value, +longitude.value] : [33.8938, 35.5018], valid() ? 16 : 12);
        let marker, circle;
        const icon = L.divIcon({className:'location-pin',html:'<svg viewBox="0 0 32 42" aria-hidden="true"><path d="M16 40S2 25 2 16a14 14 0 1 1 28 0c0 9-14 24-14 24Z"/><circle cx="16" cy="16" r="5"/></svg>',iconSize:[32,42],iconAnchor:[16,40]});
        const tiles = L.tileLayer(root.dataset.tileUrl, {maxZoom:19,attribution:'&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a> contributors'}).addTo(map);
        let tileNotice = false;
        tiles.on('tileerror', () => { if (!tileNotice) { tileNotice = true; status.textContent = 'The map background could not load. Check your internet connection and reload the page.'; } });
        function show() {
            if (!valid()) { if (marker) { marker.remove(); marker = null; } status.textContent = locked ? 'No location was recorded for this existing connection. Location changes remain locked.' : 'No location selected yet. Place a pin on the map.'; return; }
            const point = [+latitude.value, +longitude.value];
            if (!marker) {
                marker = L.marker(point, {icon,draggable:!locked,title:locked?'Recorded service location':'Drag to choose service location',keyboard:true}).addTo(map);
                if (!locked) marker.on('dragend', () => select(marker.getLatLng()));
            } else marker.setLatLng(point);
            if (radius && Number.isFinite(+radius.value) && +radius.value > 0) {
                if (!circle) circle = L.circle(point, {radius:+radius.value,color:'#087F70',weight:2,fillColor:'#C7F53C',fillOpacity:.18}).addTo(map);
                else circle.setLatLng(point).setRadius(+radius.value);
            }
            status.textContent = root.dataset.mapPickedText || `Selected location: ${point[0].toFixed(6)}, ${point[1].toFixed(6)}${radius ? ` · radius ${Number(radius.value).toLocaleString()} m` : ''}`;
        }
        function select(point) {
            if (locked) return;
            latitude.value = point.lat.toFixed(7); longitude.value = ((((point.lng + 180) % 360) + 360) % 360 - 180).toFixed(7);
            latitude.dispatchEvent(new Event('change', {bubbles:true})); show();
        }
        map.on('click', event => select(event.latlng));
        root.querySelector('[data-map-center]')?.addEventListener('click', () => select(map.getCenter()));
        root.querySelector('[data-map-locate]')?.addEventListener('click', () => {
            if (!navigator.geolocation) { status.textContent = 'Your browser cannot locate you. Choose the location on the map.'; return; }
            status.textContent = 'Requesting your location…';
            navigator.geolocation.getCurrentPosition(position => {
                const point = {lat:position.coords.latitude,lng:position.coords.longitude};
                select(point);map.setView(point,17);
            }, () => { status.textContent = 'Location access was unavailable. You can still choose your location on the map.'; }, {enableHighAccuracy:true,timeout:12000,maximumAge:60000});
        });
        root.addEventListener('location:prefill', () => {
            show();
            if (valid()) map.setView([+latitude.value, +longitude.value], 16);
        });
        radius?.addEventListener('input', show);
        radius?.addEventListener('change', () => { if (circle && +radius.value >= 1 && +radius.value <= 100000) map.fitBounds(circle.getBounds(),{padding:[24,24],maxZoom:17}); });
        root.closest('form')?.addEventListener('submit', event => {
            if (!locked && root.dataset.mapOptional !== 'true' && !valid()) { event.preventDefault(); status.textContent = 'Choose a point on the map before saving.'; canvas.focus(); }
        });
        show();if (valid() && circle) map.fitBounds(circle.getBounds(),{padding:[24,24],maxZoom:17});
        new ResizeObserver(() => map.invalidateSize()).observe(canvas);
    }
    document.querySelectorAll('[data-location-picker]').forEach(initialize);
})();
