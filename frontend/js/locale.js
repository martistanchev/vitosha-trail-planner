const translations = {
    en: {
        settings: 'Settings',
        close: 'Close settings',
        language: 'Language',
        browser: 'Browser default',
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
        map: 'Illustrative map',
        north: 'N',
        preview: 'Sample route',
        segmentDifficulty: 'Difficulty',
        aleko: 'Aleko Hut',
        cherni: 'Cherni Vrah',
        smallRezen: 'Malak Rezen',
        bigRezen: 'Golyam Rezen',
        startHeight: '{value} m',
        endHeight: '{value} m',
        smallHeight: '2,182 m',
        bigHeight: '2,278 m',
        newRoute: 'New route',
        reset: 'Reset fields',
        start: 'Starting point',
        end: 'Destination',
        waypoint: 'Add waypoint',
        stop: 'Waypoint',
        selectPoint: 'Choose a point',
        timeLimit: 'Time limit',
        difficultyLimit: 'Max. difficulty',
        minutes: 'min',
        optimize: 'Optimise for',
        fastest: 'Minimum time',
        easiest: 'Minimum effort',
        find: 'Find route',
        planning: 'Finding a route…',
        routeReady: 'Route received.',
        invalidRequest: 'Check the route settings and try again.',
        timeExceeded: 'Increase the time limit to at least {value} min.',
        difficultyExceeded: 'Increase the difficulty limit to at least {value}/10.',
        noRoute: 'No route matches your settings.',
        routeFailed: 'Could not load the route. Please try again.',
        route: 'Aleko Hut – Cherni Vrah',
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
        demo: 'This preview always shows the sample route.'
    },
    bg: {
        settings: 'Настройки',
        close: 'Затвори настройките',
        language: 'Език',
        browser: 'Според браузъра',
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
        map: 'Илюстративна карта',
        north: 'С',
        preview: 'Примерен маршрут',
        segmentDifficulty: 'Трудност',
        aleko: 'Хижа Алеко',
        cherni: 'Черни връх',
        smallRezen: 'Малък Резен',
        bigRezen: 'Голям Резен',
        startHeight: '{value} м',
        endHeight: '{value} м',
        smallHeight: '2182 м',
        bigHeight: '2278 м',
        newRoute: 'Нов маршрут',
        reset: 'Изчисти полетата',
        start: 'Начална точка',
        end: 'Крайна точка',
        waypoint: 'Добави междинна точка',
        stop: 'Междинна точка',
        selectPoint: 'Избери точка',
        timeLimit: 'Макс. време',
        difficultyLimit: 'Макс. трудност',
        minutes: 'мин.',
        optimize: 'Оптимизация',
        fastest: 'Минимално време',
        easiest: 'Минимално усилие',
        find: 'Намери маршрут',
        planning: 'Търсене на маршрут…',
        routeReady: 'Маршрутът е получен.',
        invalidRequest: 'Провери настройките на маршрута и опитай отново.',
        timeExceeded: 'Увеличи времето на поне {value} мин.',
        difficultyExceeded: 'Увеличи максималната трудност на поне {value}/10.',
        noRoute: 'Няма маршрут, който отговаря на тези условия.',
        routeFailed: 'Маршрутът не се зареди. Опитай отново.',
        route: 'Хижа Алеко – Черни връх',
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
        demo: 'В този изглед се показва само примерният маршрут.'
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

function translateText(element) {
    const language = document.documentElement.lang;
    const text = translations[language][element.dataset.text];

    let value = element.dataset.value ?? '';

    if (value !== '' && Number.isFinite(Number(value))) {
        value = Number(value).toLocaleString(language, {
            maximumFractionDigits: 1
        });
    }

    element.textContent = text.replace('{value}', value);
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
