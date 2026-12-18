function initSearch(role) {
    const input = pointFields[role];
    const list = document.getElementById(role + '-list');

    let matches = [];
    let active = -1;

    function close() {
        list.hidden = true;
        input.setAttribute('aria-expanded', 'false');
        input.removeAttribute('aria-activedescendant');
        active = -1;
    }

    function search(query) {
        const text = query.trim().toLowerCase();
        const taken = selectedIds(role);

        matches = pois.filter((poi) => !taken.includes(poi.nearestNodeId)
            && poi.name.toLowerCase().includes(text));

        active = -1;
        input.removeAttribute('aria-activedescendant');
        list.replaceChildren();

        matches.forEach((poi, index) => {
            const item = document.createElement('li');
            const detail = document.createElement('small');

            item.id = role + '-option-' + index;
            item.setAttribute('role', 'option');
            item.dataset.index = index;
            detail.textContent = describePoi(poi);
            item.append(poi.name, detail);
            list.appendChild(item);
        });

        if (!matches.length) {
            const empty = document.createElement('li');
            setText(empty, 'noMatches');
            list.appendChild(empty);
        }

        list.hidden = false;
        input.setAttribute('aria-expanded', 'true');
    }

    function choose(index) {
        const poi = matches[index];

        if (!poi) return;

        close();
        selectPoint(role, poi);
        input.blur();
    }

    input.addEventListener('focus', () => {
        input.select();
        search('');
    });

    input.addEventListener('click', () => {
        if (list.hidden) search('');
    });

    input.addEventListener('input', () => {
        search(input.value);
    });

    input.addEventListener('keydown', (event) => {
        if (event.isComposing) return;

        if (event.key === 'Escape') {
            input.value = selection[role]?.name || '';
            close();
            return;
        }

        if (event.key === 'Enter' && !list.hidden) {
            event.preventDefault();
            const exact = matches.findIndex((poi) => poi.name.toLowerCase() === input.value.trim().toLowerCase());
            choose(active >= 0 ? active : Math.max(0, exact));
            return;
        }

        if (event.key !== 'ArrowDown' && event.key !== 'ArrowUp') return;

        event.preventDefault();

        if (list.hidden) search('');
        if (!matches.length) return;

        if (active >= 0) list.children[active].setAttribute('aria-selected', 'false');

        if (event.key === 'ArrowDown') {
            active = active === matches.length - 1 ? 0 : active + 1;
        } else {
            active = active <= 0 ? matches.length - 1 : active - 1;
        }

        const item = list.children[active];

        item.setAttribute('aria-selected', 'true');
        input.setAttribute('aria-activedescendant', item.id);
        item.scrollIntoView({ block: 'nearest' });
    });

    // keep the input focused until the click
    list.addEventListener('mousedown', (event) => event.preventDefault());
    list.addEventListener('click', (event) => {
        const item = event.target.closest('[data-index]');
        if (item) choose(Number(item.dataset.index));
    });

    input.addEventListener('blur', () => {
        if (!list.hidden && input.value.trim()) {
            const exact = matches.filter((poi) => poi.name.toLowerCase() === input.value.trim().toLowerCase());
            if (exact.length === 1 && exact[0] !== selection[role]) selectPoint(role, exact[0]);
        }

        close();
        input.value = selection[role]?.name || '';
    });
}
