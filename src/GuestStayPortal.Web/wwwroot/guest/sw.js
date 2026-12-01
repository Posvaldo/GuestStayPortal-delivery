/* Service worker del portal del huésped (alcance /p). Solo guarda recursos estáticos y la página sin conexión.
   Nunca guarda HTML con la estancia, los pedidos ni las respuestas de pago: las páginas van siempre a la red.
   Guest portal worker (scope /p): static files and the offline page only; pages with data always use the network. */
const VERSION = 'v1';
const STATIC_CACHE = 'gsp-guest-static-' + VERSION;
const OFFLINE_URL = '/guest/offline.html';

self.addEventListener('install', (event) => {
  event.waitUntil(
    caches.open(STATIC_CACHE).then((cache) => cache.add(OFFLINE_URL)).then(() => self.skipWaiting()),
  );
});

self.addEventListener('activate', (event) => {
  event.waitUntil(
    caches.keys()
      .then((keys) => Promise.all(keys.filter((k) => k.startsWith('gsp-guest-') && k !== STATIC_CACHE).map((k) => caches.delete(k))))
      .then(() => self.clients.claim()),
  );
});

const STATIC_DESTINATIONS = ['style', 'script', 'font', 'image'];
const FONT_HOSTS = /(^|\.)(fonts\.googleapis\.com|fonts\.gstatic\.com)$/;

function isStaticAsset(request, url) {
  if (request.method !== 'GET' || !STATIC_DESTINATIONS.includes(request.destination)) return false;
  if (url.origin === self.location.origin) return /^\/(css|js|icons)\//.test(url.pathname) || url.pathname === '/favicon.ico';
  return FONT_HOSTS.test(url.hostname);
}

self.addEventListener('fetch', (event) => {
  const request = event.request;
  const url = new URL(request.url);

  // Portal pages: network first; with no network, only the page that says internet is needed.
  if (request.mode === 'navigate' && url.origin === self.location.origin && url.pathname.startsWith('/p/')) {
    event.respondWith(fetch(request).catch(() => caches.match(OFFLINE_URL)));
    return;
  }

  if (isStaticAsset(request, url)) {
    event.respondWith(
      caches.open(STATIC_CACHE).then(async (cache) => {
        const hit = await cache.match(request);
        if (hit) return hit;
        const response = await fetch(request);
        if (response.ok || response.type === 'opaque') cache.put(request, response.clone());
        return response;
      }),
    );
  }
});
