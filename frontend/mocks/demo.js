// sample responses only, the real planner runs on the server
export const examples = {
    fast: { start: 154, end: 280, stops: [], time: 180, difficulty: 6, mode: 0 },
    effort: { start: 301, end: 154, stops: [303, 302], time: 280, difficulty: 7.5, mode: 1 },
    time: { start: 304, end: 280, stops: [305, 306], time: 90, difficulty: 8, mode: 0 },
    storm: { start: 305, end: 280, stops: [307], time: 300, difficulty: 3, mode: 0 },
    fallback: { start: 305, end: 308, stops: [], time: 180, difficulty: 6, mode: 0 },
    loop: { start: 154, end: 154, stops: [195], time: 180, difficulty: 6, mode: 0 }
};

const paths = {
    effort: { ids: [301, 302, 303, 154], scores: [6, 4.5, 5], minutes: 264, effort: 534 },
    time: { ids: [304, 305, 306, 280], scores: [4, 5, 6], minutes: 250, effort: 505 },
    storm: { ids: [305, 307, 280], scores: [5.2, 5], minutes: 205, effort: 415 },
    fallback: { ids: [305, 308], scores: [3.5], minutes: 55, effort: 93.5 },
    loop: { ids: [154, 195, 154], scores: [4.5, 3.8], minutes: 112, effort: 206 }
};

export async function plan(request, signal, pois) {
    const { startNodeId, endNodeId, mandatoryNodeIds, maxTimeMinutes, maxDifficultyIndex } = request;

    const key = Object.keys(examples).find((name) => {
        const sample = examples[name];

        return sample.start === startNodeId && sample.end === endNodeId
            && sample.stops.length === mandatoryNodeIds.length
            && sample.stops.every((id) => mandatoryNodeIds.includes(id));
    });

    function node(id) {
        const place = pois.find((poi) => poi.nearestNodeId === id);
        return { ...place, id };
    }

    if (!key) {
        return {
            isSuccess: true,
            sketch: true,
            pathNodes: [startNodeId, ...mandatoryNodeIds, endNodeId].map(node)
        };
    }

    let result;

    if (key === 'fast') {
        result = await requestJson('./mocks/route.json', { signal });
    } else {
        const path = paths[key];

        result = {
            isSuccess: true,
            totalTimeMinutes: path.minutes,
            totalEffortWeight: path.effort,
            maxEdgeDifficulty: Math.max(...path.scores),
            pathNodes: path.ids.map(node),
            edgeDifficulties: path.scores,
            appliedWeather: {
                temperatureCelsius: 8,
                windSpeedMetersPerSec: key === 'storm' ? 18 : 4,
                precipitationMmPerHour: key === 'storm' ? 10 : 0,
                isFromFallbackCache: key === 'fallback'
            }
        };
    }

    if (result.maxEdgeDifficulty > maxDifficultyIndex) {
        return {
            isSuccess: false,
            errorCode: 'DIFFICULTY_EXCEEDED',
            minRequiredDifficultyThreshold: result.maxEdgeDifficulty,
            appliedWeather: result.appliedWeather
        };
    }

    if (result.totalTimeMinutes > maxTimeMinutes) {
        if (key === 'fast') return requestJson('./mocks/error.json', { signal });

        return {
            isSuccess: false,
            errorCode: 'TIME_LIMIT_EXCEEDED',
            minPossibleTimeMinutes: result.totalTimeMinutes,
            appliedWeather: result.appliedWeather
        };
    }

    return result;
}
