const planButton = document.getElementById('plan-route');
const message = document.getElementById('diagnostics');
const retryRoute = document.getElementById('retry-route');
const retryPois = document.getElementById('retry-pois');
const example = document.getElementById('example');
const remember = document.getElementById('remember');
const mobile = window.matchMedia('(max-width: 760px)');

let pending;
let map;

function getPreference(key, options) {
    try {
        const value = localStorage.getItem('vitosha.' + key);
        return options.includes(value) ? value : 'auto';
    } catch {
        return 'auto';
    }
}

function savePreference(key, value) {
    try {
        localStorage.setItem('vitosha.' + key, value);
    } catch {
        // storage might be off
    }
}

function loadLimits() {
    try {
        const limits = JSON.parse(localStorage.getItem('vitosha.limits'));

        if (!limits || !Number.isInteger(limits.time) || limits.time < 15 || limits.time > 1440
            || !Number.isFinite(limits.difficulty) || limits.difficulty < 1 || limits.difficulty > 10
            || limits.difficulty % 0.5 !== 0 || ![0, 1].includes(limits.mode)) return;

        remember.checked = true;
        setLimits(limits);
    } catch {
        remember.checked = false;
    }
}

function setLimits({ time, difficulty, mode }) {
    const fields = plannerForm.elements;

    fields.maxTimeMinutes.value = time;
    fields.maxDifficultyIndex.value = difficulty;
    fields.mode.value = String(mode);
}

function saveLimits() {
    if (!remember.checked) {
        savePreference('limits', 'null');
        return;
    }

    const fields = plannerForm.elements;

    if (!fields.maxTimeMinutes.validity.valid || !fields.maxDifficultyIndex.validity.valid) return;

    savePreference('limits', JSON.stringify({
        time: fields.maxTimeMinutes.valueAsNumber,
        difficulty: fields.maxDifficultyIndex.valueAsNumber,
        mode: Number(fields.mode.value)
    }));
}

function applyExample() {
    const sample = demo.examples[example.value];
    if (!sample) return;

    const getPoint = (id) => pois.find((poi) => poi.nearestNodeId === id);

    selection.start = getPoint(sample.start);
    selection.end = getPoint(sample.end);
    selection.stops = sample.stops.map(getPoint);
    roundTrip.checked = sample.start === sample.end;
    waypoints.open = false;

    const selected = example.value;

    setLimits(sample);
    updatePoints();
    example.value = selected;
    map.fitBounds([selection.start, ...selection.stops, selection.end].map((poi) => [
        poi.latitude, poi.longitude
    ]), { padding: [40, 40], maxZoom: 14 });
}

function setLoading(loading) {
    planButton.disabled = loading || !pois.length;
    plannerForm.setAttribute('aria-busy', String(loading));
    setText(planButton.querySelector('[data-text]'), loading ? 'planning' : 'find');
}

function clearResults() {
    pending?.abort();
    pending = null;

    clearProfilePosition();
    clearRoute();
    results.hidden = true;
    routeTotals.hidden = true;
    routeDetails.hidden = true;
    weather.hidden = true;
    warnings.hidden = true;
    message.hidden = true;
    retryRoute.hidden = true;
    document.body.classList.remove('show-result');

    setLoading(false);
    map.invalidateSize({ pan: false });
}

function showMessage(key, value, extra) {
    results.hidden = false;
    message.hidden = false;
    setText(message, key, value, extra);
}

function errorKey(error) {
    const keys = ['timeout', 'offline', 'serverError', 'unavailableApi', 'invalidData', 'emptyPois', 'invalidRequest'];
    return keys.includes(error.message) ? error.message : 'routeFailed';
}

function showRouteError(result) {
    const { errorCode, minPossibleTimeMinutes, minRequiredDifficultyThreshold } = result;

    if (errorCode === 'TIME_LIMIT_EXCEEDED' && Number.isFinite(minPossibleTimeMinutes)) {
        const minutes = Math.ceil(minPossibleTimeMinutes);
        showMessage(minutes === minPossibleTimeMinutes ? 'timeMinimum' : 'timeExceeded', minPossibleTimeMinutes, minutes);
    } else if (errorCode === 'DIFFICULTY_EXCEEDED' && Number.isFinite(minRequiredDifficultyThreshold)) {
        const limit = Math.ceil(minRequiredDifficultyThreshold * 2) / 2;
        showMessage(limit === minRequiredDifficultyThreshold ? 'difficultyMinimum' : 'difficultyExceeded', minRequiredDifficultyThreshold, limit);
    } else if (['INVALID_REQUEST', 'INVALID_NODES', 'INVALID_MANDATORY_NODE', 'TOO_MANY_MANDATORY_POIS'].includes(errorCode)) {
        showMessage('invalidRequest');
    } else if (errorCode === 'NO_FEASIBLE_EFFORT_ROUTE') {
        showMessage('noEffortRoute');
    } else if (errorCode === 'PATH_RECONSTRUCTION_ERROR') {
        showMessage('routeFailed');
    } else {
        showMessage('noRoute');
    }
}

function validRequest(request) {
    const { startNodeId, endNodeId, mandatoryNodeIds } = request;
    const fields = plannerForm.elements;

    if (!Number.isInteger(endNodeId)) {
        showPointHint('selectPoint');
        return false;
    }

    if (startNodeId === endNodeId && (!roundTrip.checked || !mandatoryNodeIds.length)) {
        showPointHint(roundTrip.checked ? 'needStop' : 'sameEndpoints');
        waypoints.open = true;
        return false;
    }

    if (mandatoryNodeIds.includes(startNodeId) || mandatoryNodeIds.includes(endNodeId)
        || mandatoryNodeIds.length > maxWaypoints || new Set(mandatoryNodeIds).size !== mandatoryNodeIds.length) {
        showPointHint('pointUsed');
        return false;
    }

    if (!fields.maxTimeMinutes.validity.valid) {
        fields.maxTimeMinutes.focus();
        showPointHint('invalidTime');
        return false;
    }

    if (!fields.maxDifficultyIndex.validity.valid) {
        fields.maxDifficultyIndex.focus();
        showPointHint('invalidDifficulty');
        return false;
    }

    return true;
}

async function submitRoute(event) {
    event.preventDefault();

    if (planButton.disabled) return;

    const request = getRouteRequest();

    if (!validRequest(request)) return;

    clearResults();
    showPointHint(null);
    saveLimits();
    setLoading(true);

    const controller = new AbortController();
    pending = controller;

    try {
        const result = await planRoute(request, controller.signal);
        if (controller.signal.aborted) return;

        showWeather(result);

        if (!result.isSuccess) {
            showRouteError(result);
            return;
        }

        const points = renderResults(result);
        document.body.classList.add('show-result');

        if (useMocks) showMessage(result.sketch ? 'sketch' : 'demo');

        if (mobile.matches) {
            document.getElementById('edit').focus({ preventScroll: true });
            window.scrollTo(0, 0);
        }

        profilePanel.hidden = !window.Chart;
        renderRoute(map, result, mobile.matches);
        if (window.Chart) {
            try {
                renderElevation(points);
            } catch {
                profilePanel.hidden = true;
                showMessage('chartFailed');
            }
        }
    } catch (error) {
        if (controller.signal.aborted) return;

        clearRoute();
        routeDetails.hidden = true;
        routeTotals.hidden = true;
        document.body.classList.remove('show-result');
        showMessage(errorKey(error));
        retryRoute.hidden = error.message === 'invalidRequest';
    } finally {
        if (pending === controller) {
            pending = null;
            setLoading(false);
            if (mobile.matches && routeTotals.hidden) {
                results.scrollIntoView({ block: 'nearest' });
            }
        }
    }
}

async function loadPois() {
    const loader = document.getElementById('load-points');
    const status = document.getElementById('poi-status');

    retryPois.hidden = true;
    setText(status, 'loading');
    setLoading(false);

    try {
        const places = await getPois();
        markers = renderPois(map, places);
        pois = places;
    } catch (error) {
        setText(status, errorKey(error));
        retryPois.hidden = false;
        return;
    }

    loader.hidden = true;
    document.getElementById('examples').hidden = !useMocks;
    initPointSelection();
    setLoading(false);
}

function initPlanner() {
    map = initMap();
    profilePanel.hidden = !window.Chart;

    plannerForm.addEventListener('submit', submitRoute);
    plannerForm.addEventListener('input', (event) => {
        if (event.target !== example) example.value = '';
        if (pending || !results.hidden) clearResults();
    });

    plannerForm.addEventListener('reset', () => {
        clearResults();
        requestAnimationFrame(saveLimits);
    });

    retryPois.addEventListener('click', loadPois);
    retryRoute.addEventListener('click', () => plannerForm.requestSubmit());
    remember.addEventListener('change', saveLimits);
    plannerForm.addEventListener('change', (event) => {
        if (remember.checked && ['maxTimeMinutes', 'maxDifficultyIndex', 'mode'].includes(event.target.name)) {
            saveLimits();
        }
    });
    example.addEventListener('change', applyExample);

    document.getElementById('edit').addEventListener('click', () => {
        clearResults();
        plannerForm.querySelector('h2').scrollIntoView({ block: 'nearest' });
    });

    function refit() {
        if (map.hasLayer(routeLines)) fitRoute(map, mobile.matches);
        else map.invalidateSize({ pan: false });
    }

    profilePanel.addEventListener('toggle', () => {
        if (!profilePanel.open) clearProfilePosition();
        refit();
    });

    const observer = new ResizeObserver(refit);
    observer.observe(document.getElementById('map'));
    observer.observe(document.getElementById('summary'));

    loadLimits();
    loadPois();
}

initLanguage();
initTheme();

if (window.L) {
    initPlanner();
} else {
    setText(document.getElementById('poi-status'), 'mapFailed');
    retryPois.hidden = false;
    retryPois.addEventListener('click', () => window.location.reload());
}
