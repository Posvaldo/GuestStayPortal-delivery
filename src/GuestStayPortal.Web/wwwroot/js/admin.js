/* Panel: filtros plegables, registro del service worker y aviso de instalación (PWA). */
(() => {
  // Filtros: siempre abiertos en escritorio; plegados en teléfono y tablet salvo que haya filtros activos.
  const filters = document.querySelector('details.filters');
  if (filters) {
    const desktop = window.matchMedia('(min-width: 1024px)');
    const sync = () => { if (desktop.matches) filters.open = true; };
    if (!desktop.matches && filters.dataset.active !== 'true') filters.open = false;
    sync();
    desktop.addEventListener('change', sync);
  }

  // Mostrar/ocultar contraseña: los botones nacen ocultos y solo existen con JavaScript.
  document.querySelectorAll('button.reveal').forEach((button) => {
    const input = document.getElementById(button.dataset.reveal);
    if (!input) return;
    button.hidden = false;
    button.addEventListener('click', () => {
      const show = input.type === 'password';
      input.type = show ? 'text' : 'password';
      button.setAttribute('aria-pressed', String(show));
      button.setAttribute('aria-label', show ? 'Ocultar contraseña' : 'Mostrar contraseña');
    });
  });

  // Pestañas Todas/Activas/Próximas: filtran las filas ya cargadas, sin recargar.
  const tabs = document.querySelectorAll('.tab[data-phase-filter]');
  if (tabs.length) {
    const rows = document.querySelectorAll('tr[data-phase]');
    const count = document.querySelector('.results .card-subtitle');
    tabs.forEach((tab) => {
      tab.addEventListener('click', () => {
        tabs.forEach((t) => t.setAttribute('aria-pressed', String(t === tab)));
        const phase = tab.dataset.phaseFilter;
        let visible = 0;
        rows.forEach((row) => {
          const show = !phase || row.dataset.phase === phase;
          row.hidden = !show;
          if (show) visible += 1;
        });
        if (count) count.textContent = `${visible} reserva${visible === 1 ? '' : 's'} encontrada${visible === 1 ? '' : 's'}`;
      });
    });
  }

  if ('serviceWorker' in navigator) {
    navigator.serviceWorker.register('/admin/sw.js', { scope: '/admin' }).catch(() => { /* sin SW el panel funciona igual */ });
  }

  const banner = document.getElementById('install-banner');
  if (!banner) return;
  const KEY = 'gsp-install-dismissed';
  const read = () => { try { return localStorage.getItem(KEY) === '1'; } catch { return false; } };
  const write = () => { try { localStorage.setItem(KEY, '1'); } catch { /* sin almacenamiento: se vuelve a mostrar */ } };
  const standalone = window.matchMedia('(display-mode: standalone)').matches || window.navigator.standalone === true;
  if (standalone || read()) return;

  const android = document.getElementById('install-android');
  const ios = document.getElementById('install-ios');
  const show = (el) => { el.hidden = false; banner.hidden = false; };
  let deferred = null;

  window.addEventListener('beforeinstallprompt', (event) => {
    event.preventDefault();
    deferred = event;
    show(android);
  });

  if (/iphone|ipad|ipod/i.test(navigator.userAgent)) show(ios);

  document.getElementById('install-button')?.addEventListener('click', async () => {
    if (!deferred) return;
    deferred.prompt();
    await deferred.userChoice;
    deferred = null;
    banner.hidden = true;
  });
  document.getElementById('install-dismiss')?.addEventListener('click', () => { write(); banner.hidden = true; });
  window.addEventListener('appinstalled', () => { banner.hidden = true; });
})();
