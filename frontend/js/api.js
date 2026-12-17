const useMocks = true;

async function getPois() {
    const url = useMocks ? './mocks/pois.json' : '/api/pois';
    const response = await fetch(url);

    if (!response.ok) {
        throw new Error('Failed to load POIs');
    }

    return response.json();
}

async function planRoute(request, signal) {
    let response;

    if (useMocks) {
        // sample route takes 105 min
        const file = request.maxTimeMinutes < 105 ? 'error' : 'route';
        response = await fetch(`./mocks/${file}.json`, { signal });
    } else {
        response = await fetch('/api/routes/plan', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify(request),
            signal
        });
    }

    if (response.status === 400) {
        return { isSuccess: false, errorCode: 'INVALID_REQUEST' };
    }

    if (!response.ok && response.status !== 422) {
        throw new Error(`Route request failed (${response.status})`);
    }

    const result = await response.json();

    if (response.status === 422 || result.isSuccess === false) {
        return { ...result, isSuccess: false };
    }

    if (!result.isSuccess || !Array.isArray(result.pathNodes) || result.pathNodes.length < 2) {
        throw new Error('Invalid route response');
    }

    return result;
}
