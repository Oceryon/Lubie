// Ce que Blazor ne sait pas faire seul : les fenêtres modales, le bouton retour, le retour dans l'appli, le thème.

const ouvertes = [];

function retirer(dialogue) {
    const i = ouvertes.findIndex(f => f.dialogue === dialogue);
    return i < 0 ? null : ouvertes.splice(i, 1)[0];
}

// Le bouton retour du téléphone ferme la feuille au lieu de quitter l'écran.
window.addEventListener('popstate', () => {
    const feuille = ouvertes.pop();
    if (!feuille) return;
    feuille.dialogue.close();
    feuille.cote.invokeMethodAsync('Fermee');
});

export function ouvrir(dialogue, cote) {
    if (ouvertes.some(f => f.dialogue === dialogue)) return;
    ouvertes.push({ dialogue, cote });
    history.pushState({ ...history.state, feuille: true }, '');
    dialogue.oncancel = e => { e.preventDefault(); cote.invokeMethodAsync('Demandee'); };
    dialogue.onclick = e => { if (e.target === dialogue) cote.invokeMethodAsync('Demandee'); };
    dialogue.showModal();
    dialogue.scrollTop = 0;
}

export async function fermer(dialogue) {
    if (!retirer(dialogue)) return;
    dialogue.close();
    await reculer(1);
}

function reculer(pas) {
    return new Promise(fini => {
        window.addEventListener('popstate', fini, { once: true });
        setTimeout(fini, 400);
        history.go(-pas);
    });
}

// Le clavier recouvre la page sans la réduire (navigateurs de téléphone) : la feuille se pose alors dessus, pas dessous.
// L'appli Android réduit la page elle-même ; il ne reste alors qu'à garder sous les yeux le champ où l'on écrit.
const vue = window.visualViewport;

function suivreLeClavier() {
    const cache = vue.scale > 1.01 ? 0 : Math.round(innerHeight - vue.height - vue.offsetTop);
    // En dessous, c'est la barre d'adresse qui bouge.
    document.documentElement.style.setProperty('--clavier', (cache > 80 ? cache : 0) + 'px');
    const champ = document.activeElement;
    if (champ?.matches('input, textarea, select') && champ.closest('dialog')) requestAnimationFrame(() => champ.scrollIntoView({ block: 'nearest' }));
}

vue?.addEventListener('resize', suivreLeClavier);
vue?.addEventListener('scroll', suivreLeClavier);

// Avant d'aller ailleurs sur demande extérieure : une feuille oubliée fausserait le bouton retour.
export async function toutFermer() {
    const feuilles = ouvertes.splice(0);
    if (!feuilles.length) return;
    for (const { dialogue, cote } of feuilles) {
        dialogue.close();
        cote.invokeMethodAsync('Fermee');
    }
    await reculer(feuilles.length);
}

export function suivreLeRetour(cote) {
    document.addEventListener('visibilitychange', () => { if (document.visibilityState === 'visible') cote.invokeMethodAsync('Revenue'); });
}

// Après le tour de Blazor, qui ramène en haut toute page nouvelle.
export function montrer(id) {
    requestAnimationFrame(() => requestAnimationFrame(() => document.getElementById(id)?.scrollIntoView({ block: 'start' })));
}

export function theme(nom) {
    if (nom === 'auto') delete document.documentElement.dataset.theme;
    else document.documentElement.dataset.theme = nom === 'sombre' ? 'sombre' : 'clair';
    const fond = getComputedStyle(document.documentElement).getPropertyValue('--fond').trim();
    document.querySelectorAll('meta[name=theme-color]').forEach(m => m.setAttribute('content', fond));
}

// --- La sauvegarde protégée : AES-GCM 256, la clé tirée du mot de passe par PBKDF2-SHA-256.
// Fait ici et non en C# : .NET ne sait pas chiffrer dans un navigateur.

const TOURS = 600000;
const enTexte = octets => { let t = ''; for (let i = 0; i < octets.length; i += 32768) t += String.fromCharCode(...octets.subarray(i, i + 32768)); return btoa(t); };
const enOctets = texte => Uint8Array.from(atob(texte), c => c.charCodeAt(0));

async function cle(motDePasse, sel, tours, usage) {
    // La même lettre accentuée a deux écritures possibles selon le clavier : une seule est gardée.
    const brute = await crypto.subtle.importKey('raw', new TextEncoder().encode(motDePasse.normalize('NFC')), 'PBKDF2', false, ['deriveKey']);
    return crypto.subtle.deriveKey({ name: 'PBKDF2', hash: 'SHA-256', salt: sel, iterations: tours }, brute, { name: 'AES-GCM', length: 256 }, false, [usage]);
}

export async function proteger(contenu, motDePasse, format) {
    const sel = crypto.getRandomValues(new Uint8Array(16)), depart = crypto.getRandomValues(new Uint8Array(12));
    const donnees = await crypto.subtle.encrypt({ name: 'AES-GCM', iv: depart }, await cle(motDePasse, sel, TOURS, 'encrypt'), new TextEncoder().encode(contenu));
    return JSON.stringify({ format, version: 1, tours: TOURS, sel: enTexte(sel), depart: enTexte(depart), donnees: enTexte(new Uint8Array(donnees)) }, null, 1);
}

// Rend le contenu, ou rien : mot de passe faux et fichier abîmé ne se distinguent pas.
export async function ouvrirLaProtegee(fichier, motDePasse) {
    try {
        const { version, tours, sel, depart, donnees } = JSON.parse(fichier);
        // Un fichier trafiqué pourrait demander un calcul sans fin.
        if (version !== 1 || !(tours >= 100000 && tours <= 5000000)) return null;
        const clair = await crypto.subtle.decrypt({ name: 'AES-GCM', iv: enOctets(depart) }, await cle(motDePasse, enOctets(sel), tours, 'decrypt'), enOctets(donnees));
        return new TextDecoder().decode(clair);
    } catch { return null; }
}

export function telecharger(nom, contenu, type) {
    const adresse = URL.createObjectURL(new Blob([contenu], { type }));
    const lien = Object.assign(document.createElement('a'), { href: adresse, download: nom });
    lien.click();
    setTimeout(() => URL.revokeObjectURL(adresse), 10000);
}
