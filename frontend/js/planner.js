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