// Progressive enhancement: chip clicks filter the already-rendered cards and capsules, with no fetch.
// Rules match the server (Filtering/ProjectFilter.cs): OR within a group, AND between role and type,
// chips toggle additively. The server renders every project (non-matching ones `hidden`) with
// data-roles / data-type, and renders the chip links, so the page works without this script.
(() => {
    const view = document.getElementById('project-view');
    if (!view) return;

    const words = (text) => (text || '').split(/\s+/).filter(Boolean);
    const state = { role: new Set(words(view.dataset.roles)), type: new Set(words(view.dataset.types)) };

    const chips = [...view.querySelectorAll('.filter-chip[data-group]')];
    const items = [...view.querySelectorAll('.project-card, .project-capsule')];
    const grid = view.querySelector('.project-grid');
    const capsules = view.querySelector('.project-capsules');
    const bar = view.querySelector('.filter-bar');
    const status = view.querySelector('#filter-status');

    const matches = (item) =>
        (state.type.size === 0 || state.type.has(item.dataset.type)) &&
        (state.role.size === 0 || words(item.dataset.roles).some((r) => state.role.has(r)));

    // Same shape as ProjectFilter.Href: values in chip order, "/" when nothing is selected.
    const href = (group, next) => {
        const parts = [];
        for (const g of ['role', 'type']) {
            const values = g === group ? next : state[g];
            const inChipOrder = chips.filter((c) => c.dataset.group === g).map((c) => c.dataset.value);
            const ordered = [...inChipOrder.filter((v) => values.has(v)), ...[...values].filter((v) => !inChipOrder.includes(v))];
            for (const v of ordered) parts.push(`${g}=${v}`);
        }
        return parts.length ? `/?${parts.join('&')}` : '/';
    };

    const toggled = (chip) => {
        const next = new Set(state[chip.dataset.group]);
        if (!next.delete(chip.dataset.value)) next.add(chip.dataset.value);
        return next;
    };

    const isFiltered = () => state.role.size > 0 || state.type.size > 0;

    function ensureClear() {
        let clear = bar?.querySelector('.filter-bar__clear');
        if (isFiltered() && !clear && bar) {
            clear = Object.assign(document.createElement('a'), { className: 'filter-bar__clear', href: '/', textContent: 'Clear filters' });
            bar.append(clear);
        } else if (!isFiltered() && clear) {
            clear.remove();
        }
    }

    function ensureEmpty(anyMatch) {
        let empty = view.querySelector('.filter-empty');
        if (!anyMatch && !empty) {
            empty = document.createElement('p');
            empty.className = 'filter-empty';
            empty.append('No projects match these filters. ');
            empty.append(Object.assign(document.createElement('a'), { href: '/', textContent: 'Clear filters' }));
            (bar ?? view).after(empty);
        } else if (anyMatch && empty) {
            empty.remove();
        }
    }

    // Fade rather than vanish: add .is-fading, then set [hidden] once the CSS transition has had time to
    // finish. State (not the DOM) is the source of truth, so a later render simply cancels a pending hide.
    // Under reduced motion there is no transition, so changes are immediate.
    const FADE_MS = 220;
    const reduceMotion = window.matchMedia('(prefers-reduced-motion: reduce)');
    const timers = new WeakMap();

    function setVisible(el, show) {
        clearTimeout(timers.get(el));
        const animate = !reduceMotion.matches;
        if (show) {
            if (el.hidden) {
                el.hidden = false;
                if (animate) {
                    el.classList.add('is-fading');
                    void el.offsetWidth; // commit the faded state so removing the class transitions
                }
            }
            el.classList.remove('is-fading');
        } else if (el.hidden) {
            el.classList.remove('is-fading');
        } else if (animate) {
            el.classList.add('is-fading');
            timers.set(el, setTimeout(() => { el.hidden = true; el.classList.remove('is-fading'); }, FADE_MS));
        } else {
            el.hidden = true;
            el.classList.remove('is-fading');
        }
    }

    function render() {
        view.classList.add('is-filtering'); // stops the CSS entrance animation replaying on un-hide
        let shown = 0, shownFull = 0, shownMini = 0;
        for (const item of items) {
            const show = matches(item);
            setVisible(item, show);
            if (show) {
                shown++;
                if (item.classList.contains('project-card')) shownFull++; else shownMini++;
            }
        }
        if (grid) setVisible(grid, shownFull > 0);
        if (capsules) setVisible(capsules, shownMini > 0);

        for (const chip of chips) {
            const active = state[chip.dataset.group].has(chip.dataset.value);
            if (active) chip.setAttribute('aria-current', 'true'); else chip.removeAttribute('aria-current');
            chip.setAttribute('href', href(chip.dataset.group, toggled(chip)));
        }
        ensureClear();
        ensureEmpty(shown > 0);
        if (status) status.textContent = shown === 0 ? 'No projects match' : `${shown} ${shown === 1 ? 'project' : 'projects'} shown`;

        // replaceState, not pushState: filtering is a view tweak, not navigation, and it never scrolls.
        history.replaceState(history.state, '', href('role', state.role));
    }

    view.addEventListener('click', (e) => {
        if (e.defaultPrevented || e.button !== 0 || e.metaKey || e.ctrlKey || e.shiftKey || e.altKey) return;
        const link = e.target.closest?.('.filter-chip[data-group], .filter-bar__clear, .filter-empty a');
        if (!link || !view.contains(link)) return;
        e.preventDefault();
        if (link.classList.contains('filter-chip')) {
            state[link.dataset.group] = toggled(link);
        } else {
            state.role.clear();
            state.type.clear();
            // The clicked link is about to be removed; keep keyboard focus on something that stays.
            chips[0]?.focus({ preventScroll: true });
        }
        render();
    });
})();
