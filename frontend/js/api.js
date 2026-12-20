const useMocks = apiBase === '';
let demo;

async function requestJson(url, options = {}) {
    const controller = new AbortController();
    const timeout = setTimeout(() => controller.abort(), 15000);
    const cancel = () => controller.abort();

    options.signal?.addEventListener('abort', cancel);

    try {
        const response = await fetch(url, { ...options, signal: controller.signal });

        if (response.status === 503) throw new Error('unavailableApi');
        if (response.status === 400) throw new Error('invalidRequest');

        if (!response.ok && response.status !== 422) {
            throw new Error('serverError');
        }

        const data = await response.json();

        if (!data || (response.status === 422 && data.isSuccess !== false)) {
            throw new Error('invalidData');
        }

        return data;
    } catch (error) {
        if (options.signal?.aborted) throw error;
        if (controller.signal.aborted) throw new Error('timeout');
        if (error instanceof SyntaxError) throw new Error('invalidData');
        if (error instanceof TypeError) throw new Error('offline');

        throw error;
    } finally {
        clearTimeout(timeout);
        options.signal?.removeEventListener('abort', cancel);
    }
}

function validCoordinates(point) {
    return Number.isFinite(point?.latitude) && Math.abs(point.latitude) <= 90
        && Number.isFinite(point.longitude) && Math.abs(point.longitude) <= 180
        && Number.isFinite(point.elevationMeters);
}

async function getPois() {
    if (useMocks) demo = await requestJson('./mocks/routes.json');

    const pois = await requestJson(useMocks ? './mocks/pois.json' : apiBase + '/pois');

    if (!Array.isArray(pois)) throw new Error('invalidData');

    const places = pois.filter((poi) => validCoordinates(poi)
        && Number.isInteger(poi.nearestNodeId)
        && typeof poi.name === 'string' && poi.name.trim());

    if (new Set(places.map((poi) => poi.nearestNodeId)).size < 2) {
        throw new Error(pois.length > places.length ? 'invalidData' : 'emptyPois');
    }

    return places;
}

async function planRoute(request, signal) {
    let result;

    if (useMocks) {
        console.log('mocs');
        
        const sample = Object.values(demo).find(({ request: saved }) => {
            return saved.startNodeId === request.startNodeId
                && saved.endNodeId === request.endNodeId
                && saved.mode === request.mode
                && saved.maxTimeMinutes === request.maxTimeMinutes
                && saved.maxDifficultyIndex === request.maxDifficultyIndex
                && saved.mandatoryNodeIds.length === request.mandatoryNodeIds.length
                && saved.mandatoryNodeIds.every((id) => request.mandatoryNodeIds.includes(id));
        });

        if (!sample) throw new Error('noExample');
        result = sample.response;
    } else {
        result = await requestJson(apiBase + '/routes/plan', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify(request),
            signal
        });
    }

    if (result.isSuccess === false) return result;

    const { pathNodes, totalTimeMinutes, totalEffortWeight, maxEdgeDifficulty } = result;

    if (result.isSuccess !== true || !Array.isArray(pathNodes) || pathNodes.length < 2
        || !pathNodes.every((node) => validCoordinates(node) && Number.isInteger(node.id))
        || pathNodes[0].id !== request.startNodeId || pathNodes.at(-1).id !== request.endNodeId
        || !request.mandatoryNodeIds.every((id) => pathNodes.some((node) => node.id === id))) {
        throw new Error('invalidData');
    }

    if (!Number.isFinite(totalTimeMinutes) || totalTimeMinutes < 0
        || !Number.isFinite(totalEffortWeight) || totalEffortWeight < 0
        || !Number.isFinite(maxEdgeDifficulty) || maxEdgeDifficulty < 1 || maxEdgeDifficulty > 10) {
        throw new Error('invalidData');
    }

    return result;
}
