/* solar altitude using the day of the year and UTC time, not always on point!!! */
function isNight(date, coordinates) {
    if (!coordinates) {
        const hour = date.getHours();
        return hour < 7 || hour >= 19;
    }

    const { latitude, longitude } = coordinates;
    const radians = Math.PI / 180;
    const year = date.getUTCFullYear();
    const day = (date - Date.UTC(year, 0, 1)) / 86400000 + 1;
    const angle = (day - 81) * 2 * Math.PI / 365;
    const declination = 23.44 * radians * Math.sin(angle);

    //clock time for the difference between mean and apparent solar time. test?
    const correction = 9.87 * Math.sin(2 * angle) - 7.53 * Math.cos(angle) - 1.5 * Math.sin(angle);
    const utcMinutes = date.getUTCHours() * 60 + date.getUTCMinutes();
    const hourAngle = ((utcMinutes + correction) / 4 + longitude - 180) * radians;

    const altitude = Math.sin(latitude * radians) * Math.sin(declination)
        + Math.cos(latitude * radians) * Math.cos(declination) * Math.cos(hourAngle);

    return altitude < Math.sin(-0.833 * radians);
}

function initTheme() {
    const select = document.getElementById('theme');
    const system = window.matchMedia('(prefers-color-scheme: dark)');
    const automatic = document.getElementById('auto-settings');
    const locationButton = document.getElementById('location');
    const hint = document.getElementById('daylight');
    const useVitosha = Intl.DateTimeFormat().resolvedOptions().timeZone === 'Europe/Sofia';
    let coordinates = useVitosha ? { latitude: 42.56, longitude: 23.28 } : null;

    function setHint(key) {
        hint.dataset.text = key;
        hint.textContent = translations[document.documentElement.lang][key];
    }

    function applyTheme() {
        let theme = select.value;

        if (theme === 'system') {
            theme = system.matches ? 'dark' : 'light';
        } else if (theme === 'auto') {
            theme = system.matches || isNight(new Date(), coordinates) ? 'dark' : 'light';
        }

        if (document.documentElement.dataset.theme !== theme) {
            document.documentElement.dataset.theme = theme;
            refreshElevation();
        }

        automatic.hidden = select.value !== 'auto';
    }

    function locationFailed() {
        locationButton.disabled = false;
        setHint('unavailable');
    }

    // only ask on user click coord stay in memory until the page close
    locationButton.addEventListener('click', () => {
        if (!navigator.geolocation) {
            locationFailed();
            return;
        }

        locationButton.disabled = true;
        setHint('locating');

        navigator.geolocation.getCurrentPosition(({ coords }) => {
            coordinates = coords;
            locationButton.hidden = true;
            setHint('local');
            applyTheme();
        }, locationFailed, { timeout: 8000, maximumAge: 600000 });
    });

    select.value = getPreference('theme', ['auto', 'light', 'dark', 'system']);
    select.addEventListener('change', () => {
        savePreference('theme', select.value);
        applyTheme();
    });

    system.addEventListener('change', applyTheme);
    document.addEventListener('visibilitychange', applyTheme);
    window.setInterval(applyTheme, 60000);

    setHint(useVitosha ? 'mountain' : 'clock');
    applyTheme();
}
