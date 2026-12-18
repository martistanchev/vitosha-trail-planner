const results = document.getElementById('results');
const routeTotals = document.getElementById('route-totals');
const routeDetails = document.getElementById('route-details');
const profilePanel = document.getElementById('profile');
const canvas = document.getElementById('elevation-chart');

let elevationChart;

function getElevationProfile(nodes) {
    let meters = 0;
    let ascent = 0;
    let descent = 0;

    const points = nodes.map((node, index) => {
        if (index > 0) {
            const previous = nodes[index - 1];
            const change = node.elevationMeters - previous.elevationMeters;

            if (change > 0) {
                ascent += change;
            } else {
                descent -= change;
            }

            meters += map.distance(
                [previous.latitude, previous.longitude],
                [node.latitude, node.longitude]
            );
        }

        return {
            x: meters / 1000,
            y: node.elevationMeters
        };
    });

    return { points, ascent, descent };
}

function setResultValue(key, value) {
    const element = results.querySelector(`[data-text="${key}"]`);

    element.dataset.value = value;

    translateText(element);
}

function renderResults(result) {
    const { pathNodes, totalTimeMinutes, maxEdgeDifficulty, totalEffortWeight } = result;

    const start = selection.start;
    const end = roundTrip.checked ? start : selection.end;
    const order = document.getElementById('visit-order');
    const stops = new Map(selection.stops.map((poi) => [poi.nearestNodeId, poi.name]));
    const names = [];

    // the server can change the order
    pathNodes.forEach((node) => {
        if (stops.has(node.id)) {
            names.push(stops.get(node.id));
            stops.delete(node.id);
        }
    });

    document.getElementById('route-title').textContent = start.name + ' – ' + end.name;
    order.hidden = !names.length;
    if (names.length) setText(order, 'via', names.join(' → '));

    const { points, ascent, descent } = getElevationProfile(pathNodes);
    const distance = Number.isFinite(result.distanceMeters) ? result.distanceMeters / 1000 : points.at(-1).x;
    const gain = Number.isFinite(result.elevationGainMeters) ? result.elevationGainMeters : ascent;
    const sketch = useMocks && result.sketch;

    setResultValue('distanceValue', distance);
    setResultValue('ascentValue', Math.round(gain));
    setResultValue('descentValue', Math.round(descent));

    for (const key of ['timeValue', 'difficultyValue', 'effortValue']) {
        const cell = results.querySelector('[data-text="' + key + '"]').closest('dd');
        cell.parentElement.hidden = sketch;
    }

    if (!sketch) {
        setResultValue('timeValue', Math.ceil(totalTimeMinutes));
        setResultValue('difficultyValue', maxEdgeDifficulty);
        setResultValue('effortValue', totalEffortWeight);
    }

    setResultValue('startHeight', points[0].y);
    setResultValue('endHeight', points.at(-1).y);

    results.hidden = false;
    routeTotals.hidden = false;
    routeDetails.hidden = false;

    return points;
}

function syncProfileMarker({ tooltip }) {
    const point = tooltip.dataPoints?.[0];

    if (!tooltip.opacity || !point || results.hidden) {
        profileMarker?.remove();
        return;
    }

    // chart and route use the same node order
    showProfileMarker(point.dataIndex);
}

function clearProfilePosition() {
    profileMarker?.remove();

    if (!elevationChart?.getActiveElements().length) return;

    elevationChart.setActiveElements([]);
    elevationChart.tooltip.setActiveElements([], { x: 0, y: 0 });
    elevationChart.draw();
}

function renderElevation(points) {
    const lang = document.documentElement.lang;
    const copy = translations[lang];
    const style = getComputedStyle(canvas);
    const color = style.color;

    const km = new Intl.NumberFormat(lang, { maximumFractionDigits: 2 });
    const m = new Intl.NumberFormat(lang, { maximumFractionDigits: 0 });

    function formatDistance(value) {
        return copy.distanceValue.replace('{value}', km.format(value));
    }

    function formatHeight(value) {
        return copy.startHeight.replace('{value}', m.format(value));
    }

    const data = {
        datasets: [{
            data: points,
            borderColor: color,
            borderWidth: parseFloat(style.strokeWidth),
            pointRadius: 0,
            tension: 0
        }]
    };

    const options = {
        responsive: true,
        maintainAspectRatio: false,
        animation: false,

        interaction: {
            mode: 'nearest',
            axis: 'x',
            intersect: false
        },

        plugins: {
            legend: {
                display: false
            },
            tooltip: {
                displayColors: false,
                external: syncProfileMarker,
                callbacks: {
                    title: ([item]) => formatDistance(item.parsed.x),
                    label: (item) => formatHeight(item.parsed.y),
                    afterLabel: (item) => {
                        const score = segmentScores[item.dataIndex - 1];
                        if (score == null) return '';

                        return copy.segmentDifficulty + ' ' + km.format(score) + '/10';
                    }
                }
            }
        },

        scales: {
            x: {
                type: 'linear',
                bounds: 'data',
                display: profilePanel.open,
                ticks: {
                    color,
                    callback: formatDistance,
                    maxTicksLimit: 5
                }
            },
            y: {
                display: profilePanel.open,
                ticks: {
                    color,
                    callback: formatHeight,
                    maxTicksLimit: 4
                }
            }
        }
    };

    if (elevationChart) {
        elevationChart.data = data;
        elevationChart.options = options;
        elevationChart.update('none');
    } else {
        elevationChart = new Chart(canvas, {
            type: 'line',
            data,
            options
        });
    }
}

function refreshElevation() {
    if (!elevationChart || routeDetails.hidden) return;

    renderElevation(elevationChart.data.datasets[0].data);
}

profilePanel.addEventListener('toggle', refreshElevation);

// tap outside the chart to clear the selection
document.addEventListener('pointerdown', (event) => {
    if (event.target !== canvas && !results.hidden) {
        clearProfilePosition();
    }
});

canvas.addEventListener('pointercancel', clearProfilePosition);

canvas.addEventListener('click', (event) => {
    if (profilePanel.open) {
        event.preventDefault();
    }
});