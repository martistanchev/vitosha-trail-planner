const translations = {
    en: {
        settings: 'Settings',
        close: 'Close settings',
        language: 'Language',
        browser: 'Browser default',
        mapStyle: 'Map style',
        satellite: 'Satellite',
        standardMap: 'Standard',
        mapFallback: 'Satellite imagery is unavailable. Showing the standard map.',
        appearance: 'Theme',
        auto: 'Automatic',
        system: 'System default',
        light: 'Light',
        dark: 'Dark',
        locate: 'Use local sunrise and sunset',
        locating: 'Checking location…',
        unavailable: 'Location unavailable. Using the default schedule.',
        mountain: 'Dark after sunset on Vitosha or when your system is dark.',
        clock: 'Dark from 19:00 to 07:00 local time or when your system is dark.',
        local: 'Dark after local sunset or when your system is dark.',
        map: 'Map of Vitosha',
        startHeight: '{value} m',
        endHeight: '{value} m',
        newRoute: 'New route',
        reset: 'Reset fields',
        start: 'Starting point',
        end: 'Destination',
        waypoint: 'Add waypoint',
        stop: 'Waypoint',
        selectPoint: 'Select a destination from the list.',
        timeLimit: 'Time limit',
        difficultyLimit: 'Max. difficulty',
        minutes: 'min',
        optimize: 'Optimise for',
        fastest: 'Minimum time',
        easiest: 'Minimum effort',
        find: 'Find route',
        planning: 'Finding a route…',
        invalidRequest: 'Check the route settings and try again.',
        timeMinimum: 'This route needs at least {value} min.',
        timeExceeded: 'Minimum time is {value} min. Set the limit to at least {extra} min.',
        noRoute: 'No route connects these places at this difficulty. Increase the limit or change the stops.',
        fromHere: 'Start',
        stopHere: 'Waypoint',
        toHere: 'End',
        closePlace: 'Close place details',
        caseBlocked: '7. No feasible route',
        noExample: 'This combination has no sample response. Select a demo route or use the live planner.',
        routeFailed: 'Could not load the route. Please try again.',
        distance: 'Distance',
        duration: 'Time',
        difficulty: 'Max difficulty',
        ascent: 'Ascent',
        descent: 'Descent',
        effort: 'Effort',
        distanceValue: '{value} km',
        timeValue: '{value} min',
        difficultyValue: '{value}/10',
        ascentValue: '{value} m',
        descentValue: '{value} m',
        effortValue: '{value}',
        profile: 'Elevation profile',
        edit: 'Edit route',
        demo: 'Sample data only. Do not use for navigation.',
        remember: 'Remember limits and mode',
        loading: 'Loading places…',
        retry: 'Retry',
        nearest: 'Nearest start',
        swap: 'Swap',
        roundTrip: 'Round trip',
        needStop: 'Add a waypoint for a round trip.',
        removeStop: 'Remove waypoint',
        sameEndpoints: 'Choose different starting and ending points.',
        stopLimit: 'You can add up to five waypoints.',
        pointUsed: 'This place is already on the route.',
        noMatches: 'No matching places',
        noLocation: 'Location unavailable. Choose a starting point manually.',
        nearestStop: 'The nearest place is already a waypoint.',
        nearestSet: 'The nearest available place is set as your start.',
        invalidTime: 'Enter a whole number from 15 to 1440 minutes.',
        invalidDifficulty: 'Choose a difficulty from 1 to 10 in steps of 0.5.',
        invalidData: 'The server returned incomplete or invalid data.',
        emptyPois: 'At least two connected places are needed.',
        serverError: 'A server error occurred. Please try again.',
        unavailableApi: 'The trail network is not available yet. Try again shortly.',
        timeout: 'The server took too long to respond.',
        offline: 'Cannot reach the server. Check your connection.',
        mapFailed: 'The map failed to load. Check your connection.',
        chartFailed: 'The elevation chart is unavailable.',
        noEffortRoute: 'No route fits both limits. Try increasing the time or difficulty.',
        results: 'Route results',
        via: 'Via {value}',
        temperature: 'Air {value} °C',
        wind: 'Wind {value} m/s',
        rain: 'Precipitation {value} mm/h',
        highWind: 'Strong wind.',
        heavyRain: 'Heavy precipitation.',
        ice: 'Possible icing.',
        backup: 'Backup weather data is in use.',
        cached: 'Weather service unavailable. Using the last saved forecast.',
        seasonal: 'Weather service unavailable. Using seasonal estimates.',
        noWeather: 'Weather data is unavailable.',
        example: 'Demo routes',
        custom: 'Choose an example',
        caseFast: '1. Fastest route',
        caseEffort: '2. Minimum effort',
        caseTime: '3. Time limit',
        caseStorm: '4. Storm',
        caseFallback: '5. Backup weather',
        caseLoop: '6. Round trip',
        categories: {
            hut: 'Hut',
            peak: 'Peak',
            shelter: 'Shelter',
            fountain: 'Fountain',
            landmark: 'Landmark'
        }
    },
    bg: {
        settings: 'Настройки',
        close: 'Затвори настройките',
        language: 'Език',
        browser: 'Според браузъра',
        mapStyle: 'Изглед на картата',
        satellite: 'Сателитен',
        standardMap: 'Стандартен',
        mapFallback: 'Няма достъп до сателитните снимки. Показана е стандартната карта.',
        appearance: 'Тема',
        auto: 'Автоматична',
        system: 'Според системата',
        light: 'Светла',
        dark: 'Тъмна',
        locate: 'Използвай местния изгрев и залез',
        locating: 'Определяне на местоположението…',
        unavailable: 'Местоположението е недостъпно. Използва се обичайният график.',
        mountain: 'Тъмна тема след залез на Витоша или при тъмна системна тема.',
        clock: 'Тъмна тема от 19:00 до 07:00 местно време или при тъмна системна тема.',
        local: 'Тъмна тема след местния залез или при тъмна системна тема.',
        map: 'Карта на Витоша',
        startHeight: '{value} м',
        endHeight: '{value} м',
        newRoute: 'Нов маршрут',
        reset: 'Изчисти полетата',
        start: 'Начална точка',
        end: 'Крайна точка',
        waypoint: 'Добави междинна точка',
        stop: 'Междинна точка',
        selectPoint: 'Избери крайна точка от списъка.',
        timeLimit: 'Макс. време',
        difficultyLimit: 'Макс. трудност',
        minutes: 'мин.',
        optimize: 'Оптимизация',
        fastest: 'Минимално време',
        easiest: 'Минимално усилие',
        find: 'Намери маршрут',
        planning: 'Търсене на маршрут…',
        invalidRequest: 'Провери настройките на маршрута и опитай отново.',
        timeMinimum: 'За маршрута са нужни поне {value} мин.',
        timeExceeded: 'Минималното време е {value} мин. Задай поне {extra} мин.',
        noRoute: 'Няма маршрут през тези точки при избраната трудност. Увеличи прага или промени точките.',
        fromHere: 'Начало',
        stopHere: 'Междинна',
        toHere: 'Край',
        closePlace: 'Затвори информацията за обекта',
        caseBlocked: '7. Няма допустим маршрут',
        noExample: 'Няма пример за тази комбинация. Избери примерен маршрут или използвай сървъра.',
        routeFailed: 'Маршрутът не се зареди. Опитай отново.',
        distance: 'Разстояние',
        duration: 'Време',
        difficulty: 'Макс. трудност',
        ascent: 'Изкачване',
        descent: 'Спускане',
        effort: 'Усилие',
        distanceValue: '{value} км',
        timeValue: '{value} мин.',
        difficultyValue: '{value}/10',
        ascentValue: '{value} м',
        descentValue: '{value} м',
        effortValue: '{value}',
        profile: 'Височинен профил',
        edit: 'Промени маршрута',
        demo: 'Примерни данни. Не използвай за навигация.',
        remember: 'Запомни ограниченията и режима',
        loading: 'Зареждане на обектите…',
        retry: 'Опитай отново',
        nearest: 'Най-близко начало',
        swap: 'Размени',
        roundTrip: 'Кръгов маршрут',
        needStop: 'Добави междинна точка за кръгов маршрут.',
        removeStop: 'Премахни междинната точка',
        sameEndpoints: 'Избери различни начална и крайна точка.',
        stopLimit: 'Можеш да добавиш до пет междинни точки.',
        pointUsed: 'Този обект вече е част от маршрута.',
        noMatches: 'Няма намерени обекти',
        noLocation: 'Местоположението е недостъпно. Избери начална точка ръчно.',
        nearestStop: 'Най-близкият обект вече е междинна точка.',
        nearestSet: 'За начало е избран най-близкият обект.',
        invalidTime: 'Въведи цяло число от 15 до 1440 минути.',
        invalidDifficulty: 'Избери трудност от 1 до 10 със стъпка 0,5.',
        invalidData: 'Сървърът върна непълни или невалидни данни.',
        emptyPois: 'Нужни са поне два обекта, свързани с пътеките.',
        serverError: 'Възникна грешка в сървъра. Опитай отново.',
        unavailableApi: 'Мрежата от пътеки още не е достъпна. Опитай отново след малко.',
        timeout: 'Времето за отговор от сървъра изтече.',
        offline: 'Няма връзка със сървъра. Провери интернет връзката.',
        mapFailed: 'Картата не се зареди. Провери интернет връзката.',
        chartFailed: 'Височинният профил е недостъпен.',
        noEffortRoute: 'Няма маршрут в зададените граници. Увеличи времето или трудността.',
        results: 'Резултати за маршрута',
        via: 'През {value}',
        temperature: 'Темп. {value} °C',
        wind: 'Вятър {value} м/с',
        rain: 'Валеж {value} мм/ч',
        highWind: 'Силен вятър.',
        heavyRain: 'Интензивен валеж.',
        ice: 'Възможно заледяване.',
        backup: 'Използвани са резервни метеоданни.',
        cached: 'Метеоуслугата е недостъпна. Използвана е последната запазена прогноза.',
        seasonal: 'Метеоуслугата е недостъпна. Използвани са ориентировъчни сезонни стойности.',
        noWeather: 'Липсват данни за времето.',
        example: 'Примерни маршрути',
        custom: 'Избери пример',
        caseFast: '1. Най-бърз маршрут',
        caseEffort: '2. Минимално усилие',
        caseTime: '3. Недостатъчно време',
        caseStorm: '4. Буря',
        caseFallback: '5. Резервни метеоданни',
        caseLoop: '6. Кръгов маршрут',
        categories: {
            hut: 'Хижа',
            peak: 'Връх',
            shelter: 'Заслон',
            fountain: 'Чешма',
            landmark: 'Забележителност'
        }
    }
};

function getBrowserLanguage() {
    const locales = navigator.languages?.length ? navigator.languages : [navigator.language];

    for (const locale of locales) {
        const language = locale.toLowerCase().split('-')[0];

        if (language === 'bg' || language === 'en') {
            return language;
        }
    }

    return 'en';
}

function setText(element, key, value = '', extra = '') {
    element.dataset.text = key;
    element.dataset.value = value;
    element.dataset.extra = extra;
    translateText(element);
}

function translateText(element) {
    const language = document.documentElement.lang;
    const { text, value, extra } = element.dataset;
    const copy = translations[language][text];

    function format(number) {
        if (!number || !Number.isFinite(Number(number))) return number || '';

        return Number(number).toLocaleString(language, {
            maximumFractionDigits: text === 'timeExceeded' ? 3 : 1
        });
    }

    element.textContent = copy.replace('{extra}', () => format(extra)).replace('{value}', () => format(value));
}

function initLanguage() {
    const select = document.getElementById('language');

    function applyLanguage() {
        const language = select.value === 'auto' ? getBrowserLanguage() : select.value;
        const copy = translations[language];

        document.documentElement.lang = language;
        document.title = 'Vitosha Explorer – ' + copy.newRoute;

        document.querySelectorAll('[data-text]').forEach(translateText);

        document.querySelectorAll('[data-label]').forEach((element) => {
            element.setAttribute('aria-label', copy[element.dataset.label]);
        });

        markers.forEach(({ marker, poi }) => {
            const icon = marker.getElement();
            if (icon) {
                icon.title = poi.name + ' · ' + describePoi(poi);
                icon.setAttribute('aria-label', icon.title);
            }
            if (marker.isPopupOpen()) marker.getPopup().update();
        });

        refreshElevation();
    }

    select.value = getPreference('language', ['auto', 'bg', 'en']);
    select.addEventListener('change', () => {
        savePreference('language', select.value);
        applyLanguage();
    });

    window.addEventListener('languagechange', applyLanguage);
    applyLanguage();
}
