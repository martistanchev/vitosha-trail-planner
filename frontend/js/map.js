const routeLine = L.polyline([], {
    renderer: L.canvas(),
    interactive: false
});

let profileMarker;

function showProfileMarker(index) {
    const position = routeLine.getLatLngs()[index];

    if (!position || !map.hasLayer(routeLine)) {
        profileMarker?.remove();
        return;
    }

    if (!profileMarker) {
        profileMarker = L.marker(position, {
            icon: L.divIcon({
                className: 'profile-marker',
                iconSize: [16, 16]
            }),
            interactive: false,
            keyboard: false,
            zIndexOffset: 1000
        });
    }

    profileMarker.setLatLng(position).addTo(map);
}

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
        button.disabled = !canSelectPoint(role, poi.nearestNodeId);

        button.addEventListener('click', () => {
            selectPoint(role, poi.nearestNodeId);
            marker.closePopup();
        });

        popup.appendChild(button);
    });

    return popup;
}

function renderRoute(map, pathNodes, isMobile) {
    const points = pathNodes.map((node) => [
        node.latitude,
        node.longitude
    ]);

    const style = getComputedStyle(map.getPane('overlayPane'));

    routeLine.setStyle({
        color: style.stroke,
        weight: parseFloat(style.strokeWidth)
    });

    routeLine.setLatLngs(points).addTo(map);

    map.closePopup();
    fitRoute(map, isMobile);
}

function fitRoute(map, isMobile) {
    map.invalidateSize({ pan: false });

    const options = {
        padding: [32, 32],
        maxZoom: 16,
        animate: false
    };

    // leave space for desktop panels
    if (!isMobile) {
        const planner = document.getElementById('planner');
        const message = document.getElementById('diagnostics');
        const profile = document.getElementById('profile');

        options.paddingTopLeft = [
            planner.getBoundingClientRect().right + 24,
            message.getBoundingClientRect().bottom + 24
        ];

        options.paddingBottomRight = [
            64,
            profile.offsetHeight + 56
        ];
    }

    map.fitBounds(routeLine.getBounds(), options);
}