(() => {
    const current = location.pathname.toLowerCase().replace(/\/$/, '') || '/';
    for (const link of document.querySelectorAll('nav a')) {
        if (link.pathname === current) link.setAttribute('aria-current', 'page');
    }
    const motion = matchMedia('(hover: hover) and (prefers-reduced-motion: no-preference)');
    const silk = document.querySelector('.silk');
    let frame;
    document.addEventListener('pointermove', event => {
        if (!motion.matches || event.pointerType !== 'mouse') return;
        cancelAnimationFrame(frame);
        frame = requestAnimationFrame(() => {
            const x = (event.clientX / innerWidth - .5) * 46;
            const y = (event.clientY / innerHeight - .5) * 52;
            silk.style.transform = 'translate3d('+x+'px,'+y+'px,0)';
            const card = event.target.closest('article');
            if (!card) return;
            const rect = card.getBoundingClientRect();
            card.style.setProperty('--x', event.clientX - rect.left + 'px');
            card.style.setProperty('--y', event.clientY - rect.top + 'px');
        });
    });
})();