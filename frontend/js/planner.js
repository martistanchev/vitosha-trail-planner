const plannerForm = document.getElementById('planner');
const waypoints = document.getElementById('waypoints');
const waypointList = document.createElement('div');
const waypointHint = document.createElement('p');

const maxWaypoints = 5;

const pointFields = {
    start: plannerForm.elements.startNodeId,
    end: plannerForm.elements.endNodeId,
    stop: plannerForm.elements.mandatoryNodeIds
};

Object.assign(translations.en, {
    removeStop: 'Remove waypoint',
    roundTrip: 'Add at least one waypoint for a round trip.',
    stopLimit: 'You can add up to five waypoints.',
    pointUsed: 'This point is already part of your route.'
});

Object.assign(translations.bg, {
    removeStop: 'Премахни междинната точка',
    roundTrip: 'За кръгов маршрут добави поне една междинна точка.',
    stopLimit: 'Можеш да добавиш до пет междинни точки.',
    pointUsed: 'Тази точка вече е част от маршрута.'
});

// only selected stops go in the request
pointFields.stop.removeAttribute('name');

waypoints.before(waypointList);

waypointHint.className = 'hint';
waypointHint.setAttribute('role', 'status');
waypointHint.hidden = true;

waypoints.after(waypointHint);

function populateDropdowns(pois) {
    const { start, end, stop } = pointFields;

    start.replaceChildren();
    end.replaceChildren();
    stop.length = 1;

    waypointList.replaceChildren();

    pois.forEach((poi, index) => {
        start.add(new Option(poi.name, poi.nearestNodeId, index === 0, index === 0));
        end.add(new Option(poi.name, poi.nearestNodeId, index === 1, index === 1));
        stop.add(new Option(poi.name, poi.nearestNodeId));
    });
}

function getWaypointIds() {
    return new FormData(plannerForm)
        .getAll('mandatoryNodeIds')
        .map(Number);
}

function showWaypointHint(key) {
    waypointHint.hidden = !key;

    if (key) {
        waypointHint.dataset.text = key;
        waypointHint.textContent = translations[document.documentElement.lang][key];
    } else {
        delete waypointHint.dataset.text;
        waypointHint.textContent = '';
    }
}

function addWaypoint(option) {
    const row = document.createElement('div');
    const name = document.createElement('span');
    const input = document.createElement('input');
    const remove = document.createElement('button');
    const icon = document.createElement('span');
    const number = document.createElement('span');

    row.className = 'section-head';
    number.className = 'stop-number';

    name.append(number, option.text);

    input.type = 'hidden';
    input.name = 'mandatoryNodeIds';
    input.value = option.value;

    remove.type = 'button';
    remove.className = 'icon-button';
    remove.dataset.label = 'removeStop';

    remove.setAttribute(
        'aria-label',
        translations[document.documentElement.lang].removeStop
    );

    icon.className = 'icon close-icon';
    icon.setAttribute('aria-hidden', 'true');

    remove.appendChild(icon);

    remove.addEventListener('click', () => {
        row.remove();

        plannerForm.dispatchEvent(new Event('input', {
            bubbles: true
        }));
    });

    row.append(name, input, remove);
    waypointList.appendChild(row);
}

function initPointSelection(markers) {
    const { start, end, stop } = pointFields;

    function updatePoints() {
        const ids = getWaypointIds();
        const atLimit = ids.length >= maxWaypoints;

        // update waypoint numbers
        Array.from(waypointList.children).forEach((row, index) => {
            row.querySelector('.stop-number').textContent = (index + 1) + '. ';
        });

        stop.disabled = atLimit;

        showWaypointHint(atLimit ? 'stopLimit' : null);

        // disable already selected points
        [start, end, stop].forEach((field) => {
            Array.from(field.options).forEach((option) => {
                const isEndpoint =
                    option.value === start.value ||
                    option.value === end.value;

                option.disabled = option.value !== '' && (
                    ids.includes(Number(option.value)) ||
                    (field === stop && isEndpoint)
                );
            });
        });

        // update markers
        markers.forEach(({ marker, nodeId }) => {
            const icon = marker.getElement();

            icon.classList.toggle('is-start', start.value === nodeId);
            icon.classList.toggle('is-end', end.value === nodeId);
            icon.classList.toggle('is-stop', ids.includes(Number(nodeId)));
        });
    }

    plannerForm.addEventListener('input', (event) => {
        if (![plannerForm, start, end, stop].includes(event.target)) return;

        if (event.target === stop && stop.value) {
            const option = stop.selectedOptions[0];

            if (!stop.disabled && !option.disabled) {
                addWaypoint(option);
            }

            stop.value = '';
        }

        updatePoints();
    });

    plannerForm.addEventListener('reset', () => {
        waypointList.replaceChildren();

        waypoints.open = false;

        [start, end, stop].forEach((field) => {
            Array.from(field.options).forEach((option) => {
                option.disabled = false;
            });
        });

        stop.disabled = false;

        requestAnimationFrame(updatePoints);
    });

    updatePoints();
}

function selectPoint(role, nodeId) {
    const field = pointFields[role];

    const option = Array.from(field.options).find(
        (item) => item.value === String(nodeId)
    );

    if (!option) return;

    if (field.disabled || option.disabled) {
        showWaypointHint(field.disabled ? 'stopLimit' : 'pointUsed');
        return;
    }

    if (role === 'stop') {
        waypoints.open = true;
    }

    field.value = option.value;

    field.dispatchEvent(new Event('input', {
        bubbles: true
    }));
}

function getRouteRequest() {
    const fields = plannerForm.elements;

    return {
        startNodeId: Number(pointFields.start.value),
        endNodeId: Number(pointFields.end.value),
        mandatoryNodeIds: getWaypointIds(),
        maxTimeMinutes: fields.maxTimeMinutes.valueAsNumber,
        maxDifficultyIndex: fields.maxDifficultyIndex.valueAsNumber,
        mode: Number(fields.mode.value)
    };
}
