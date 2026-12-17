const results = document.getElementById('results');

function getRouteDistance(nodes) {
    let meters = 0;

    for (let i = 1; i < nodes.length; i++) {
        const previous = nodes[i - 1];
        const current = nodes[i];

        meters += map.distance(
            [previous.latitude, previous.longitude],
            [current.latitude, current.longitude]
        );
    }

    return meters / 1000;
}

function setResultValue(key, value) {
    const element = results.querySelector(`[data-text="${key}"]`);

    element.dataset.value = value;

    translateText(element);
}

function renderResults(result) {
    const { pathNodes, totalTimeMinutes, maxEdgeDifficulty } = result;

    const options = Array.from(pointFields.start.options);

    function getName(node) {
        const option = options.find(
            (item) => item.value === String(node.id)
        );

        return option?.text ?? '#' + node.id;
    }

    const start = getName(pathNodes[0]);
    const end = getName(pathNodes.at(-1));

    document.getElementById('route-title').textContent = `${start} – ${end}`;

    setResultValue('distanceValue', getRouteDistance(pathNodes));
    setResultValue('timeValue', Math.ceil(totalTimeMinutes));
    setResultValue('difficultyValue', maxEdgeDifficulty);

    results.hidden = false;
}