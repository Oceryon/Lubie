// Garde l'appli entière sur l'appareil : elle s'ouvre sans réseau.
self.importScripts('./service-worker-assets.js');

const prefixe = 'thymos-';
const reserve = prefixe + self.assetsManifest.version;
const utiles = [/\.wasm$/, /\.html$/, /\.js$/, /\.json$/, /\.css$/, /\.woff2$/, /\.png$/, /\.dat$/, /\.webmanifest$/];

self.addEventListener('install', e => e.waitUntil(installer()));
self.addEventListener('activate', e => e.waitUntil(faireLeMenage()));
self.addEventListener('fetch', e => {
    if (e.request.method === 'GET') e.respondWith(repondre(e.request));
    else if (e.request.method === 'POST' && new URL(e.request.url).pathname.endsWith('/partage')) e.respondWith(recevoir(e.request));
});
self.addEventListener('message', e => { if (e.data === 'prendre-la-suite') self.skipWaiting(); });

async function installer() {
    const demandes = self.assetsManifest.assets
        .filter(a => a.url !== 'service-worker.js' && utiles.some(u => u.test(a.url)))
        .map(a => new Request(a.url, { integrity: a.hash, cache: 'no-cache' }));
    await (await caches.open(reserve)).addAll(demandes);
}

async function faireLeMenage() {
    const anciennes = (await caches.keys()).filter(c => c.startsWith(prefixe) && c !== reserve);
    await Promise.all(anciennes.map(c => caches.delete(c)));
}

// Un texte partagé depuis une autre appli : il est lu ici, puis passé à la page après un dièse. Rien n'atteint le site.
async function recevoir(demande) {
    const champs = await demande.formData();
    const lire = nom => String(champs.get(nom) ?? '').slice(0, 2000);
    const texte = [lire('texte'), lire('lien')].filter(Boolean).join('\n');
    return Response.redirect(`envies#recue?sujet=${encodeURIComponent(lire('sujet'))}&texte=${encodeURIComponent(texte)}`, 303);
}

async function repondre(demande) {
    const gardee = await (await caches.open(reserve)).match(demande.mode === 'navigate' ? 'index.html' : demande);
    return gardee ?? fetch(demande);
}
