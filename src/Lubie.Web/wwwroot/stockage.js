let base;

function ouvrir() {
    return base ??= new Promise((oui, non) => {
        // L'ancien nom de l'appli : le changer ouvrirait un carnet vide.
        const demande = indexedDB.open('thymos', 1);
        demande.onupgradeneeded = () => demande.result.createObjectStore('fiches', { keyPath: ['genre', 'id'] });
        demande.onsuccess = () => oui(demande.result);
        demande.onerror = () => { base = undefined; non(demande.error); };
    });
}

async function toutes() {
    const demande = (await ouvrir()).transaction('fiches').objectStore('fiches').getAll();
    return new Promise((oui, non) => {
        demande.onsuccess = () => oui(demande.result);
        demande.onerror = () => non(demande.error);
    });
}

export async function lireTout() {
    return (await toutes()).map(f => [f.genre, f.id, f.json]);
}

// Les fiches sont déjà du JSON : mises bout à bout, elles n'en font qu'un, et passent en une fois.
export async function lireEnBloc() {
    const genres = { profil: [], envie: [], activite: [], humeur: [], reglages: [] };
    let inconnues = 0;
    for (const { genre, json } of await toutes()) Object.hasOwn(genres, genre) ? genres[genre].push(json) : inconnues++;
    return new TextEncoder().encode(`{${Object.entries(genres).map(([nom, fiches]) => `"${nom}":[${fiches.join()}]`).join()},"inconnues":${inconnues}}`);
}

// Ce qui pourrait faire disparaître le carnet sans qu'on l'ait demandé.
export async function menace() {
    if (navigator.standalone || matchMedia('(display-mode: standalone)').matches) return '';
    // Tous les navigateurs d'un iPhone sont Safari en dessous.
    if (/iPhone|iPad|iPod/.test(navigator.userAgent) || navigator.vendor.startsWith('Apple')) return 'safari';
    return await navigator.storage?.persisted?.() === false ? 'place' : '';
}

let protegee = false;

// Une seule transaction : tout passe, ou rien.
export async function ecrire(lignes, vider) {
    const transaction = (await ouvrir()).transaction('fiches', 'readwrite');
    const fiches = transaction.objectStore('fiches');
    if (vider) fiches.clear();
    for (const [genre, id, json] of lignes) fiches.put({ genre, id, json });
    await new Promise((oui, non) => {
        transaction.oncomplete = oui;
        transaction.onerror = transaction.onabort = () => non(transaction.error);
    });
    // Demande au navigateur de ne pas effacer le carnet pour gagner de la place.
    if (!protegee) {
        protegee = true;
        navigator.storage?.persist?.().catch(() => { });
    }
}
