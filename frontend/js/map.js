function initMap() {
    const map = L.map('map').setView([42.57, 23.27], 12);

    L.tileLayer('https://tile.openstreetmap.org/{z}/{x}/{y}.png', {
        maxZoom: 19,
        attribution: '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a> contributors'
    }).addTo(map);

    return map;
}

function renderPois(map, pois) {
    const icon = L.divIcon({
        className: 'poi-marker',
        iconSize: [30, 30],
        popupAnchor: [0, -15]
    });

    return pois.map((poi) => {
        const marker = L.marker([poi.latitude, poi.longitude], {
            icon,
            title: poi.name
        }).addTo(map);

        marker.bindPopup(() => createPoiPopup(poi, marker));

        return {
            marker,
            nodeId: String(poi.nearestNodeId)
        };
    });
}

function createPoiPopup(poi, marker) {
    const popup = document.createElement('div');
    const copy = translations[document.documentElement.lang];

    popup.textContent = `${poi.name} – ${poi.elevationMeters} m`;

    ['start', 'end', 'stop'].forEach((role) => {
        const button = document.createElement('button');

        button.type = 'button';
        button.className = 'text-button';
        button.dataset.text = role;
        button.textContent = copy[role];

        button.addEventListener('click', () => {
            selectPoint(role, poi.nearestNodeId);
            marker.closePopup();
        });

        popup.appendChild(button);
    });

    return popup;
}