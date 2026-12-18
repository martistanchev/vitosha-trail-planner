const routeLines = L.featureGroup();
const routeRenderer = L.canvas();
const routeLegend = document.getElementById('route-legend');

let routePoints = [];
let profileMarker;

function showProfileMarker(index) {
    const position = routePoints[index];

    if (!position || !map.hasLayer(routeLines)) {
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

function clearRoute() {
    routeLines.remove();
    routeLines.clearLayers();
    routePoints = [];
    routeLegend.hidden = true;
}

function renderRoute(map, result, isMobile) {
    const { pathNodes, edgeDifficulties } = result;
    const style = getComputedStyle(map.getPane('overlayPane'));

    // keep the original order for the chart
    routePoints = pathNodes.map((node) => [
        node.latitude,
        node.longitude
    ]);

    function drawLine(points, color) {
        L.polyline(points, {
            renderer: routeRenderer,
            interactive: false,
            weight: parseFloat(style.strokeWidth),
            color
        }).addTo(routeLines);
    }

    const hasDifficulties = Array.isArray(edgeDifficulties)
        && edgeDifficulties.length === routePoints.length - 1
        && edgeDifficulties.every((value) => Number.isFinite(value) && value >= 1 && value <= 10);

    routeLegend.hidden = !hasDifficulties;

    if (hasDifficulties) {
        const segments = { easy: [], moderate: [], hard: [] };

        edgeDifficulties.forEach((value, index) => {
            const segment = [routePoints[index], routePoints[index + 1]];

            if (value < 3) {
                segments.easy.push(segment);
            } else if (value <= 5) {
                segments.moderate.push(segment);
            } else {
                segments.hard.push(segment);
            }
        });

        // one layer per colour, keep separate stretches apart
        Object.entries(segments).forEach(([level, lines]) => {
            if (!lines.length) return;

            const swatch = routeLegend.querySelector('.' + level);
            drawLine(lines, getComputedStyle(swatch).backgroundColor);
        });
    } else {
        drawLine(routePoints, style.stroke);
    }

    routeLines.addTo(map);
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

        const top = message.getBoundingClientRect().bottom + 24;
        const bottom = profile.offsetHeight + routeLegend.offsetHeight + 56;

        // short screens with the chart open
        const hasSpace = top + bottom + 64 <= map.getSize().y;

        options.paddingTopLeft = [
            planner.getBoundingClientRect().right + 24,
            hasSpace ? top : 32
        ];

        options.paddingBottomRight = [64, hasSpace ? bottom : 32];
    }

    map.fitBounds(routeLines.getBounds(), options);
}