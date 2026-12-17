async function getPois() {
    const response = await fetch('./mocks/pois.json');

    if (!response.ok) {
        throw new Error('Failed to load POIs');
    }

    return response.json();
}