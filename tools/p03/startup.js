// Injected only in the lifecycle-probe Games fixture. Mark two frames after
// the first page and the visible offline artwork are ready for measurement.
if (location.hostname === 'tauri.localhost') {
  location.hash = 'games';
  addEventListener('DOMContentLoaded', () => {
    const ready = async () => {
      const cards = document.querySelectorAll('.game-card');
      if (!cards.length) return;
      observer.disconnect();
      const visible = [...document.querySelectorAll('.game-card img')].filter(img =>
        img.getBoundingClientRect().top < innerHeight);
      await Promise.all(visible.map(img => img.decode()));
      requestAnimationFrame(() => requestAnimationFrame(() => {
        document.title = 'P03-ready-' + cards.length;
      }));
    };
    const observer = new MutationObserver(ready);
    observer.observe(document.body, {childList: true, subtree: true});
    ready();
  });
}
