/* Portal del huésped: registro del service worker (solo estáticos y página sin conexión). Sin él, el portal funciona igual. */
if ('serviceWorker' in navigator) {
  navigator.serviceWorker.register('/guest/sw.js', { scope: '/p' }).catch(() => { /* sin SW el portal funciona igual */ });
}
