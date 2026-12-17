const plannerForm = document.getElementById('planner');

const pointFields = {
    start: plannerForm.elements.startNodeId,
    end: plannerForm.elements.endNodeId,
    stop: plannerForm.elements.mandatoryNodeIds
};

function populateDropdowns(pois) {
    const startPoint = document.getElementById('start-point');
    const endPoint = document.getElementById('end-point');
    const waypoint = document.querySelector('[name="mandatoryNodeIds"]');

    startPoint.replaceChildren();
    endPoint.replaceChildren();
    waypoint.length = 1;

    pois.forEach((poi) => {
        startPoint.add(new Option(poi.name, poi.nearestNodeId));
        endPoint.add(new Option(poi.name, poi.nearestNodeId));
        waypoint.add(new Option(poi.name, poi.nearestNodeId));
    });

    if (pois.length > 1) {
        endPoint.options[1].defaultSelected = true;
        endPoint.selectedIndex = 1;
    }
}

function initPointSelection(markers) {
    function updateMarkers() {
        markers.forEach(({ marker, nodeId }) => {
            const icon = marker.getElement();

            icon.classList.toggle('is-start', pointFields.start.value === nodeId);
            icon.classList.toggle('is-end', pointFields.end.value === nodeId);
            icon.classList.toggle('is-stop', pointFields.stop.value === nodeId);
        });
    }

    plannerForm.addEventListener('input', updateMarkers);

    plannerForm.addEventListener('reset', () => {
        requestAnimationFrame(updateMarkers);
    });

    updateMarkers();
}

function selectPoint(role, nodeId) {
    const field = pointFields[role];

    field.value = nodeId;

    if (role === 'stop') {
        document.getElementById('waypoints').open = true;
    }

    field.dispatchEvent(new Event('input', {
        bubbles: true
    }));
}