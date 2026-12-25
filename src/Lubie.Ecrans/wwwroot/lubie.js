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

export function telecharger(nom, contenu) {
    const adresse = URL.createObjectURL(new Blob([contenu], { type: 'application/json' }));
    const lien = Object.assign(document.createElement('a'), { href: adresse, download: nom });
    lien.click();
    setTimeout(() => URL.revokeObjectURL(adresse), 10000);
}
