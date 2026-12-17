function initMap() {
    const map = L.map('map').setView([42.57, 23.27], 12);

    L.tileLayer('https://tile.openstreetmap.org/{z}/{x}/{y}.png', {
        maxZoom: 19,
        attribution: '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a> contributors'
    }).addTo(map);

    return map;
}

function renderPois(map, pois) {
    pois.forEach((poi) => {
        console.log(poi);
        
        const marker = L.marker([
            poi.latitude,
            poi.longitude
        ]);

        const popup = document.createElement('div');

        popup.textContent = `${poi.name} - ${poi.elevationMeters} m`;

        marker.bindPopup(popup);
        marker.addTo(map);
    });
}