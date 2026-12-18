const weather = document.getElementById('weather');
const warnings = document.getElementById('warnings');

function showWeather(result) {
    const data = result.appliedWeather;
    const alerts = new Set();

    weather.hidden = true;
    warnings.replaceChildren();

    if (data) {
        const { temperatureCelsius, windSpeedMetersPerSec, precipitationMmPerHour } = data;

        const readings = {
            temperature: temperatureCelsius,
            wind: windSpeedMetersPerSec,
            rain: precipitationMmPerHour
        };

        Object.entries(readings).forEach(([key, value]) => {
            const item = weather.querySelector('[data-text="' + key + '"]');

            item.hidden = !Number.isFinite(value);

            if (!item.hidden) {
                setText(item, key, value);
                weather.hidden = false;
            }
        });

        if (windSpeedMetersPerSec > 12) alerts.add('highWind');
        if (precipitationMmPerHour > 5) alerts.add('heavyRain');

        if (Number.isFinite(temperatureCelsius) && temperatureCelsius <= 0 && precipitationMmPerHour > 0) {
            alerts.add('ice');
        }

        const source = typeof data.sourceWarning === 'string' ? data.sourceWarning.trim() : '';

        if (source.includes('сезонни')) {
            alerts.add('seasonal');
        } else if (source.includes('запазена прогноза')) {
            alerts.add('cached');
        } else {
            if (data.isFromFallbackCache) alerts.add('backup');
            if (source) alerts.add(source);
        }
    }

    // the api may also send the same warning as text
    const messages = Array.isArray(result.warnings) ? result.warnings : [];

    for (const message of messages) {
        if (typeof message !== 'string' || !message.trim()) continue;
        if (message === data?.sourceWarning) continue;

        if (message === 'Силен вятър.') alerts.add('highWind');
        else if (message === 'Интензивен валеж.') alerts.add('heavyRain');
        else if (message === 'Възможно заледяване.') alerts.add('ice');
        else alerts.add(message);
    }

    if (weather.hidden && !result.sketch && result.isSuccess) alerts.add('noWeather');

    if (result.isSuccess && !window.Chart) alerts.add('chartFailed');

    alerts.forEach((key) => {
        const row = document.createElement('p');

        if (Object.hasOwn(translations.bg, key) && typeof translations.bg[key] === 'string') {
            setText(row, key);
        } else {
            row.textContent = key;
        }

        warnings.appendChild(row);
    });

    warnings.hidden = !warnings.childElementCount;
}
