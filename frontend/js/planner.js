const plannerForm = document.getElementById('planner');
const pointFields = {
    start: document.getElementById('start-point'),
    end: document.getElementById('end-point'),
    stop: document.getElementById('stop-point')
};

const waypoints = document.getElementById('waypoints');
const waypointList = document.getElementById('stops');
const pointHint = document.getElementById('point-hint');
const roundTrip = document.getElementById('round-trip');
const swap = document.getElementById('swap');
const nearest = document.getElementById('nearest');
const maxWaypoints = 5;

const selection = { start: null, end: null, stops: [] };
let pois = [];
let markers = [];
let defaultStart;
let locationRequest = 0;

function showPointHint(key) {
    pointHint.hidden = !key;
    if (key) setText(pointHint, key);
}

function getWaypointIds() {
    return selection.stops.map((poi) => poi.nearestNodeId);
}

function selectedIds(role) {
    const ids = getWaypointIds();

    if (role !== 'start') ids.push(selection.start.nearestNodeId);
    if (role !== 'end' && !roundTrip.checked && selection.end) ids.push(selection.end.nearestNodeId);

    return ids;
}

function canSelectPoint(role, poi) {
    return !pointFields[role].disabled && selection[role] !== poi
        && !selectedIds(role).includes(poi.nearestNodeId);
}

function displayStops() {
    waypointList.replaceChildren();

    selection.stops.forEach((poi, index) => {
        const row = document.createElement('li');
        const name = document.createElement('span');
        const remove = document.createElement('button');
        const icon = document.createElement('span');

        name.textContent = (index + 1) + '. ' + poi.name;
        remove.type = 'button';
        remove.className = 'icon-button';
        remove.dataset.label = 'removeStop';
        remove.setAttribute('aria-label', translations[document.documentElement.lang].removeStop);

        icon.className = 'icon close-icon';
        icon.setAttribute('aria-hidden', 'true');
        remove.appendChild(icon);

        remove.addEventListener('click', () => {
            selection.stops.splice(index, 1);
            updatePoints();
            waypoints.querySelector('summary').focus();
        });

        row.append(name, remove);
        waypointList.appendChild(row);
    });
}

function updatePoints() {
    const { start, end, stop } = pointFields;
    const ids = getWaypointIds();
    const loop = roundTrip.checked;

    locationRequest++;
    nearest.disabled = false;
    end.disabled = loop;
    end.parentElement.hidden = loop;
    swap.hidden = loop;

    if (!loop && (!selection.end || selectedIds('end').includes(selection.end.nearestNodeId))) {
        const taken = selectedIds('end');
        selection.end = pois.find((poi) => !taken.includes(poi.nearestNodeId));
    }

    start.value = selection.start.name;
    end.value = loop ? start.value : selection.end?.name || '';
    swap.disabled = !selection.end;
    stop.value = '';
    stop.disabled = ids.length >= maxWaypoints;

    displayStops();
    showPointHint(stop.disabled ? 'stopLimit' : null);

    markers.forEach(({ marker, poi }) => {
        const icon = marker.getElement();
        if (!icon) return;

        const isStart = poi === selection.start;
        const isEnd = !loop && poi === selection.end;
        const isStop = selection.stops.includes(poi);

        icon.classList.toggle('is-start', isStart);
        icon.classList.toggle('is-end', isEnd);
        icon.classList.toggle('is-stop', isStop);

        marker.setZIndexOffset(isStart || isEnd || isStop ? 1000 : 0);

        if (marker.isPopupOpen()) marker.getPopup().update();
    });

    plannerForm.dispatchEvent(new Event('input', { bubbles: true }));
}

function selectPoint(role, poi) {
    if (selection[role] === poi) {
        pointFields[role].value = poi.name;
        return;
    }

    if (!canSelectPoint(role, poi)) {
        showPointHint(role === 'stop' && pointFields.stop.disabled ? 'stopLimit' : 'pointUsed');
        return;
    }

    if (role === 'stop') {
        selection.stops.push(poi);
        waypoints.open = true;
    } else {
        selection[role] = poi;
    }

    updatePoints();
}

function resetPoints() {
    selection.start = defaultStart;
    selection.end = null;
    selection.stops = [];
    roundTrip.checked = false;
    waypoints.open = false;
    updatePoints();
}

function nearestStart(automatic = false) {
    if (!navigator.geolocation) {
        if (!automatic) showPointHint('noLocation');
        return;
    }

    const request = ++locationRequest;

    nearest.disabled = true;
    if (!automatic) showPointHint('locating');

    navigator.geolocation.getCurrentPosition(({ coords }) => {
        if (request !== locationRequest) return;

        nearest.disabled = false;
        let distance = Infinity;
        let closest;

        pois.forEach((poi) => {
            const meters = map.distance(
                [coords.latitude, coords.longitude],
                [poi.latitude, poi.longitude]
            );

            if (meters < distance) {
                distance = meters;
                closest = poi;
            }
        });

        if (getWaypointIds().includes(closest.nearestNodeId)) {
            showPointHint('nearestStop');
            return;
        }

        defaultStart = closest;

        if (!roundTrip.checked && closest.nearestNodeId === selection.end?.nearestNodeId) {
            selection.end = selection.start;
        }

        selection.start = closest;
        updatePoints();
        showPointHint('nearestSet');
    }, () => {
        if (request !== locationRequest) return;
        nearest.disabled = false;
        if (!automatic) showPointHint('noLocation');
    }, { timeout: 8000, maximumAge: 300000 });
}

async function initPointSelection() {
    defaultStart = pois[0];
    roundTrip.disabled = false;

    Object.keys(pointFields).forEach((role) => {
        pointFields[role].disabled = false;
        initSearch(role);
    });

    swap.addEventListener('click', () => {
        [selection.start, selection.end] = [selection.end, selection.start];
        updatePoints();
    });

    roundTrip.addEventListener('change', () => {
        if (roundTrip.checked && !selection.stops.length) waypoints.open = true;
        updatePoints();
    });

    nearest.addEventListener('click', () => nearestStart());
    plannerForm.addEventListener('reset', () => requestAnimationFrame(resetPoints));

    resetPoints();

    // a late gps response should not change an edited route
    function cancelLocation() {
        locationRequest++;
        nearest.disabled = false;
        if (pointHint.dataset.text === 'locating') showPointHint(null);
    }

    plannerForm.addEventListener('input', cancelLocation);
    plannerForm.addEventListener('submit', cancelLocation);

    if (useMocks) return;

    const request = locationRequest;

    try {
        const permission = await navigator.permissions?.query({ name: 'geolocation' });

        if (permission?.state === 'granted' && locationRequest === request) {
            nearestStart(true);
        }
    } catch {
        // manual location button still works
    }
}

function getRouteRequest() {
    const fields = plannerForm.elements;

    return {
        startNodeId: selection.start.nearestNodeId,
        endNodeId: roundTrip.checked ? selection.start.nearestNodeId : selection.end?.nearestNodeId,
        mandatoryNodeIds: getWaypointIds(),
        maxTimeMinutes: fields.maxTimeMinutes.valueAsNumber,
        maxDifficultyIndex: fields.maxDifficultyIndex.valueAsNumber,
        mode: Number(fields.mode.value)
    };
}
