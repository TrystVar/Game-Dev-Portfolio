// Progressive enhancement: buttons and chips lean their hover shadow away from the cursor.
// Skipped for reduced motion / no hover.
(() => {
    if (matchMedia('(prefers-reduced-motion: reduce)').matches) return;

    if (matchMedia('(hover: hover)').matches) {
        document.addEventListener('pointermove', (e) => {
            const el = e.target.closest?.('.btn, .filter-chip, .filter-bar__clear');
            if (!el) return;
            const r = el.getBoundingClientRect();
            el.style.setProperty('--sx', (((e.clientX - r.left) / r.width) * 2 - 1).toFixed(2));
            el.style.setProperty('--sy', (((e.clientY - r.top) / r.height) * 2 - 1).toFixed(2));
        }, { passive: true });
    }
})();
