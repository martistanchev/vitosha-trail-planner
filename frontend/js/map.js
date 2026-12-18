const routeLines = window.L?.featureGroup();
const routeRenderer = window.L?.canvas();
const routeLegend = document.getElementById('route-legend');

let routePoints = [];
let segmentScores = [];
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

    function changeMap() {
        const useSatellite = style.value === 'satellite';

        hint.hidden = true;
        document.body.classList.toggle('satellite', useSatellite);

        if (useSatellite) {
            hasImage = false;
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
        popupAnchor: [0, -15]
    });

    return pois.map((poi) => {
        const marker = L.marker([poi.latitude, poi.longitude], {
            icon,
            title: poi.name + ' · ' + describePoi(poi)
        }).addTo(map);

        marker.bindPopup(() => createPoiPopup(poi, marker));

        return { marker, poi };
    });
}

function createPoiPopup(poi, marker) {
    const popup = document.createElement('div');
    const copy = translations[document.documentElement.lang];
    const name = document.createElement('strong');
    const description = document.createElement('p');

    name.textContent = poi.name;
    description.textContent = describePoi(poi);
    popup.append(name, description);

    ['start', 'end', 'stop'].forEach((role) => {
        if (role === 'end' && roundTrip.checked) return;

        const button = document.createElement('button');

        button.type = 'button';
        button.className = 'text-button';
        button.textContent = copy[role];
        button.disabled = !canSelectPoint(role, poi);

        button.addEventListener('click', () => {
            marker.closePopup();
            selectPoint(role, poi);
        });

        popup.appendChild(button);
    });

    return popup;
}

function clearRoute() {
    routeLines.remove();
    routeLines.clearLayers();
    routePoints = [];
    segmentScores = [];
    routeLegend.hidden = true;
}

function showSegmentScore(line, indices) {
    line.bindTooltip('', { sticky: true });

    line.on('mouseover mousemove click', (event) => {
        let closest = Infinity;
        let score;

        for (const index of indices) {
            const start = map.latLngToLayerPoint(routePoints[index]);
            const end = map.latLngToLayerPoint(routePoints[index + 1]);
            const distance = L.LineUtil.pointToSegmentDistance(event.layerPoint, start, end);

            if (distance < closest) {
                closest = distance;
                score = segmentScores[index];
            }
        }

        const lang = document.documentElement.lang;
        const value = score.toLocaleString(lang, { maximumFractionDigits: 2 });
        line.setTooltipContent(translations[lang].segmentDifficulty + ' ' + value + '/10');
    });
}

function renderRoute(map, result, isMobile) {
    const { pathNodes, edgeDifficulties } = result;
    const style = getComputedStyle(map.getPane('overlayPane'));

    // keep the original order for the chart
    routePoints = pathNodes.map((node) => [
        node.latitude,
        node.longitude
    ]);

    function drawLine(points, color, indices) {
        const line = L.polyline(points, {
            renderer: routeRenderer,
            interactive: !!indices,
            dashArray: useMocks && result.sketch ? '6 8' : null,
            weight: parseFloat(style.strokeWidth),
            color
        }).addTo(routeLines);

        if (indices) showSegmentScore(line, indices);
    }

    const hasDifficulties = Array.isArray(edgeDifficulties)
        && edgeDifficulties.length === routePoints.length - 1
        && edgeDifficulties.every((value) => Number.isFinite(value) && value >= 1 && value <= 10);

    routeLegend.hidden = !hasDifficulties;
    segmentScores = hasDifficulties ? edgeDifficulties : [];

    if (hasDifficulties) {
        const segments = { easy: [], moderate: [], hard: [] };

        edgeDifficulties.forEach((value, index) => {
            if (value < 3) {
                segments.easy.push(index);
            } else if (value <= 5) {
                segments.moderate.push(index);
            } else {
                segments.hard.push(index);
            }
        });

        // one layer per colour, keep separate stretches apart
        Object.entries(segments).forEach(([level, indices]) => {
            if (!indices.length) return;

            const swatch = routeLegend.querySelector('.' + level);
            const lines = indices.map((i) => [routePoints[i], routePoints[i + 1]]);
            drawLine(lines, getComputedStyle(swatch).backgroundColor, indices);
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
        const summary = document.getElementById('summary');
        const profile = document.getElementById('profile');

        const top = summary.getBoundingClientRect().bottom + 24;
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