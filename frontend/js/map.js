const routeLines = window.L?.featureGroup();
const routeRenderer = window.L?.canvas();
const popupTemplate = document.getElementById('poi-popup');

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
            zIndexOffset: 2000
        });
    }

    profileMarker.setLatLng(position).addTo(map);
}

function initMap() {
    const map = L.map('map').setView([42.57, 23.27], 12);
    const style = document.getElementById('map-style');
    const hint = document.getElementById('map-fallback');

    const standard = L.tileLayer('https://tile.openstreetmap.org/{z}/{x}/{y}.png', {
        maxZoom: 19,
        attribution: '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a> contributors'
    });

    const satellite = L.tileLayer('https://tiles.stadiamaps.com/tiles/alidade_satellite/{z}/{x}/{y}.jpg', {
        maxZoom: 19,
        attribution: '© CNES, Distribution Airbus DS, © Airbus DS, © PlanetObserver (Contains Copernicus Data) | '
            + '© <a href="https://stadiamaps.com/attribution/">Stadia Maps</a> '
            + '© <a href="https://openmaptiles.org/">OpenMapTiles</a> '
            + '© <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a>'
    });

    let hasImage = false;

    satellite.on('loading', () => {
        hasImage = false;
    });

    function changeMap() {
        const useSatellite = style.value === 'satellite';

        hint.hidden = true;
        document.body.classList.toggle('satellite', useSatellite);

        if (useSatellite) {
            standard.remove();
            satellite.addTo(map);
        } else {
            satellite.remove();
            standard.addTo(map);
        }
    }

    // a single missing tile shouldn't switch the whole map
    satellite.on('tileload', () => {
        hasImage = true;
    });

    satellite.on('load', () => {
        if (hasImage || !map.hasLayer(satellite)) return;

        style.value = 'standard';
        changeMap();
        hint.hidden = false;
    });

    const saved = getPreference('mapStyle', ['standard', 'satellite']);
    style.value = saved === 'auto' ? 'satellite' : saved;

    style.addEventListener('change', () => {
        savePreference('mapStyle', style.value);
        changeMap();
    });

    changeMap();

    function resizeMarkers() {
        map.getContainer().classList.toggle('overview', map.getZoom() < 13);
    }

    map.on('zoomend', resizeMarkers);
    resizeMarkers();

    return map;
}

function describePoi(poi) {
    const copy = translations[document.documentElement.lang];
    const category = copy.categories[poi.category] || poi.category;
    const height = copy.startHeight.replace('{value}', Math.round(poi.elevationMeters));

    return category ? category + ' · ' + height : height;
}

function renderPois(map, pois) {
    const icon = L.divIcon({
        className: 'poi-marker',
        iconSize: [30, 30],
        popupAnchor: [0, -4]
    });

    return pois.map((poi) => {
        const marker = L.marker([poi.latitude, poi.longitude], {
            icon,
            riseOnHover: true
        }).addTo(map);

        marker.getElement().setAttribute('aria-label', poi.name + ' · ' + describePoi(poi));

        const name = document.createElement('span');
        name.textContent = poi.name;

        marker.bindTooltip(name, {
            className: 'place-label',
            offset: [15, 0],
            opacity: 1
        });

        marker.on('popupopen tooltipopen', () => {
            if (marker.isPopupOpen()) marker.closeTooltip();
        });

        marker.bindPopup(() => createPoiPopup(poi, marker), {
            className: 'place-popup',
            minWidth: 232,
            maxWidth: 232
        });

        return { marker, poi };
    });
}

function createPoiPopup(poi, marker) {
    const popup = popupTemplate.content.firstElementChild.cloneNode(true);
    const copy = translations[document.documentElement.lang];
    const labels = { start: copy.fromHere, stop: copy.stopHere, end: copy.toHere };

    popup.querySelector('.place-name').textContent = poi.name;
    popup.querySelector('.place-category').textContent = copy.categories[poi.category] || poi.category;
    popup.querySelector('.place-height').textContent = copy.startHeight.replace('{value}', Math.round(poi.elevationMeters));

    popup.querySelectorAll('button').forEach((button) => {
        const role = button.dataset.role;

        button.hidden = role === 'end' && roundTrip.checked;
        button.textContent = labels[role];
        button.disabled = !canSelectPoint(role, poi);

        button.addEventListener('click', () => {
            marker.closePopup();
            selectPoint(role, poi);
        });
    });

    // keep the popup clear of the form
    const box = marker.getPopup();
    const left = mobile.matches ? 8 : plannerForm.getBoundingClientRect().right + 12;
    const top = !mobile.matches && !results.hidden ? document.getElementById('summary').getBoundingClientRect().bottom + 8 : 8;

    box.options.autoPanPaddingTopLeft = [left, top];
    box.options.autoPanPaddingBottomRight = [48, 12];
    box.getElement().querySelector('.leaflet-popup-close-button').setAttribute('aria-label', copy.closePlace);

    return popup;
}

function clearRoute() {
    routeLines.remove();
    routeLines.clearLayers();
    routePoints = [];
}

function renderRoute(map, result, isMobile) {
    const style = getComputedStyle(map.getPane('overlayPane'));

    routePoints = result.pathNodes.map((node) => [node.latitude, node.longitude]);

    L.polyline(routePoints, {
        renderer: routeRenderer,
        interactive: false,
        weight: parseFloat(style.strokeWidth),
        color: style.stroke
    }).addTo(routeLines);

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
        const summary = document.getElementById('summary');
        const profile = document.getElementById('profile');

        const top = summary.getBoundingClientRect().bottom + 24;
        const bottom = profile.offsetHeight + 56;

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
