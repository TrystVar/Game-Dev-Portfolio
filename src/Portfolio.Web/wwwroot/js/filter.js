// Progressive enhancement: filter chips update the project view in place, without scrolling to the top.
(() => {
    const view = () => document.getElementById('project-view');
    if (!view() || !window.fetch || !window.DOMParser) return;

    async function load(url, push) {
        try {
            const res = await fetch(url, { headers: { Accept: 'text/html' } });
            if (!res.ok) throw new Error(res.status);
            const doc = new DOMParser().parseFromString(await res.text(), 'text/html');
            const next = doc.getElementById('project-view');
            if (!next) throw new Error('no view');
            view().replaceWith(next);
            if (push) history.pushState(null, '', url);
            return true;
        } catch {
            return false;
        }
    }

    document.addEventListener('click', async (e) => {
        const link = e.target.closest?.('#project-view .filter-chip, #project-view .filter-bar__clear, #project-view .filter-empty a');
        if (!link || e.defaultPrevented || e.button !== 0 || e.metaKey || e.ctrlKey || e.shiftKey || e.altKey) return;
        e.preventDefault();
        const href = link.getAttribute('href');
        if (await load(href, true)) {
            const same = [...document.querySelectorAll('#project-view a')].find(a => a.getAttribute('href') === href)
                ?? document.querySelector('#project-view .filter-chip');
            // The clicked chip was replaced; move focus to its successor so keyboard users keep their place.
            const successor = link.classList.contains('filter-chip')
                ? [...document.querySelectorAll('#project-view .filter-chip')].find(a => a.textContent === link.textContent)
                : same;
            successor?.focus({ preventScroll: true });
        } else {
            location.href = href;
        }
    });

    window.addEventListener('popstate', async () => {
        if (!(await load(location.pathname + location.search, false))) location.reload();
    });
})();
