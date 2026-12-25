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

export async function lireTout() {
    const demande = (await ouvrir()).transaction('fiches').objectStore('fiches').getAll();
    return new Promise((oui, non) => {
        demande.onsuccess = () => oui(demande.result.map(f => [f.genre, f.id, f.json]));
        demande.onerror = () => non(demande.error);
    });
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
