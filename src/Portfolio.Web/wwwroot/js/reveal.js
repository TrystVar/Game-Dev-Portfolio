// Progressive enhancement: blocks fade and rise into place as they scroll into view, staggered when
// several enter together. Without JS (or with reduced motion) nothing is hidden.
(() => {
    if (matchMedia('(prefers-reduced-motion: reduce)').matches || !('IntersectionObserver' in window)) return;

    const targets = document.querySelectorAll([
        '.intro-banner', '.stack-box', '.ledger', '.cv-section', '.cv-intro__actions', '.journey__card',
        '.project-facts', '.media-block__item', '.filter-bar', '.project-capsules__heading',
        '.project-card', '.project-capsule', '.project-tile', '.cv-skill-group', '.site-footer__inner'
    ].join(','));

    document.documentElement.classList.add('reveal-on');
    targets.forEach((el) => el.classList.add('reveal'));

    const io = new IntersectionObserver((entries) => {
        entries.filter((e) => e.isIntersecting).forEach((e, i) => {
            const el = e.target;
            el.style.transitionDelay = `${i * 90}ms`;
            el.classList.add('is-revealed');
            io.unobserve(el);
            setTimeout(() => { el.style.transitionDelay = ''; el.classList.remove('reveal'); }, 900 + i * 90);
        });
    }, { threshold: 0.12, rootMargin: '0px 0px -6% 0px' });

    targets.forEach((el) => io.observe(el));
})();
