(() => {
    const picker = document.querySelector('[data-location-picker]');
    if (!picker || !window.L) return;

    const canvas = picker.querySelector('[data-map-canvas]');
    const latitude = picker.querySelector('[data-map-lat]');
    const longitude = picker.querySelector('[data-map-lng]');
    const status = picker.querySelector('[data-map-status]');
    const clear = picker.querySelector('[data-map-clear]');
    const saved = latitude.value !== '' && longitude.value !== ''
        && Math.abs(Number(latitude.value)) <= 90 && Math.abs(Number(longitude.value)) <= 180;
    const map = L.map(canvas, { scrollWheelZoom: false })
        .setView(saved ? [+latitude.value, +longitude.value] : [33.8938, 35.5018], saved ? 16 : 12);
    const pinIcon = L.divIcon({
        className: 'location-pin',
        html: '<svg viewBox="0 0 32 42" aria-hidden="true"><path d="M16 40S2 25 2 16a14 14 0 1 1 28 0c0 9-14 24-14 24Z"/><circle cx="16" cy="16" r="5"/></svg>',
        iconSize: [32, 42],
        iconAnchor: [16, 40]
    });
    let marker;

    function showPin(point) {
        if (marker) {
            marker.setLatLng(point);
        } else {
            marker = L.marker(point, { icon: pinIcon, draggable: true, title: 'Drag to move delivery pin' }).addTo(map);
            marker.on('dragend', () => select(marker.getLatLng()));
        }
        clear.disabled = false;
        status.textContent = 'Delivery pin set.';
    }

    function select(point) {
        const wrapped = L.latLng(point).wrap();
        latitude.value = wrapped.lat.toFixed(7);
        longitude.value = wrapped.lng.toFixed(7);
        showPin(wrapped);
    }

    L.tileLayer(picker.dataset.tileUrl, {
        maxZoom: 19,
        attribution: '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a> contributors'
    }).addTo(map).once('tileerror', () => {
        status.textContent = 'The map background could not load. Check your connection and reload the page.';
    });

    map.on('click', event => select(event.latlng));
    picker.querySelector('[data-map-center]').addEventListener('click', () => select(map.getCenter()));
    picker.querySelector('[data-map-locate]').addEventListener('click', () => {
        if (!navigator.geolocation) {
            status.textContent = 'Your browser cannot locate you. Choose the location on the map.';
            return;
        }
        status.textContent = 'Requesting your location…';
        navigator.geolocation.getCurrentPosition(position => {
            const point = L.latLng(position.coords.latitude, position.coords.longitude);
            select(point);
            map.setView(point, 17);
        }, () => {
            status.textContent = 'Location access was unavailable. You can still choose a point on the map.';
        }, { enableHighAccuracy: true, timeout: 12000, maximumAge: 60000 });
    });
    clear.addEventListener('click', () => {
        marker.remove();
        marker = undefined;
        latitude.value = longitude.value = '';
        clear.disabled = true;
        status.textContent = 'Delivery pin removed.';
    });

    if (saved) showPin([+latitude.value, +longitude.value]);
    new ResizeObserver(() => map.invalidateSize()).observe(canvas);
})();
