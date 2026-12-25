// Ouvre Lubie dans un Chrome sans fenêtre, reprend le carnet d'exemple, photographie chaque écran,
// puis coupe le réseau pour vérifier que l'appli s'ouvre toujours.
//   node outils/captures.mjs <adresse> <demo.json> <dossier> [ecrans|carnet|journal|soin|neuf]
// Sans dernier mot, les cinq parties à la suite ; avec, une seule, pour les lancer en même temps.
import { spawn } from 'node:child_process';
import { existsSync, mkdtempSync, writeFileSync, mkdirSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join, resolve } from 'node:path';

const [adresse, demo, dossier, partie] = process.argv.slice(2);
const faire = nom => !partie || partie === nom;
mkdirSync(dossier, { recursive: true });
const profil = mkdtempSync(join(tmpdir(), 'lubie-'));
const navigateur = process.env.CHROME ?? [process.env.LOCALAPPDATA, process.env.ProgramFiles, process.env['ProgramFiles(x86)']]
    .flatMap(d => [`${d}/Google/Chrome/Application/chrome.exe`, `${d}/Microsoft/Edge/Application/msedge.exe`]).find(existsSync) ?? 'google-chrome';
const chrome = spawn(navigateur,
    ['--headless=new', '--remote-debugging-port=0', `--user-data-dir=${profil}`, '--no-first-run', '--hide-scrollbars', 'about:blank']);
const attendre = ms => new Promise(r => setTimeout(r, ms));

const port = await new Promise((oui, non) => {
    let sortie = '';
    chrome.stderr.on('data', d => { sortie += d; const m = sortie.match(/127\.0\.0\.1:(\d+)/); if (m) oui(m[1]); });
    setTimeout(() => non(new Error('Chrome ne répond pas : ' + sortie)), 15000);
});
const cible = (await (await fetch(`http://127.0.0.1:${port}/json`)).json()).find(c => c.type === 'page');
const fil = new WebSocket(cible.webSocketDebuggerUrl);
await new Promise(r => fil.onopen = r);
let numero = 0;
const attentes = new Map(), erreurs = [];
fil.onmessage = m => {
    const d = JSON.parse(m.data);
    if (d.id) attentes.get(d.id)(d);
    else if (d.method === 'Runtime.exceptionThrown') erreurs.push(d.params.exceptionDetails.exception?.description ?? d.params.exceptionDetails.text);
    else if (d.method === 'Log.entryAdded' && d.params.entry.level === 'error' && !/404/.test(d.params.entry.text)) erreurs.push(d.params.entry.text);
};
const dire = (method, params = {}) => new Promise((oui, non) => {
    attentes.set(++numero, d => d.error ? non(new Error(method + ' : ' + d.error.message)) : oui(d.result));
    fil.send(JSON.stringify({ id: numero, method, params }));
});
const evaluer = async expression => {
    const r = await dire('Runtime.evaluate', { expression, awaitPromise: true, returnByValue: true });
    if (r.exceptionDetails) throw new Error(r.exceptionDetails.exception?.description ?? r.exceptionDetails.text);
    return r.result.value;
};
const jusqua = async (expression, quoi) => {
    for (let i = 0; i < 100; i++) { if (await evaluer(expression).catch(() => false)) return; await attendre(200); }
    throw new Error('Toujours pas : ' + quoi);
};
const aller = async page => { await dire('Page.navigate', { url: new URL(page, adresse).href }); await attendre(300); await jusqua(`!!document.querySelector('.barre')`, page); await attendre(500); };
const photo = async nom => writeFileSync(join(dossier, nom + '.png'), Buffer.from((await dire('Page.captureScreenshot')).data, 'base64'));
const theme = nom => dire('Emulation.setEmulatedMedia', { features: [{ name: 'prefers-color-scheme', value: nom }] });

const cliquer = async texte => {
    await jusqua(`!![...document.querySelectorAll('button, a, .bouton')].find(b => b.innerText.trim() === ${JSON.stringify(texte)})`, `le bouton « ${texte} »`);
    await evaluer(`[...document.querySelectorAll('button, a, .bouton')].find(b => b.innerText.trim() === ${JSON.stringify(texte)}).click()`);
    await attendre(400);
};
const ecrire = async (champ, valeur) => {
    await jusqua(`!!document.querySelector(${JSON.stringify(champ)})`, `le champ ${champ}`);
    await evaluer(`(() => { const c = document.querySelector(${JSON.stringify(champ)}); c.value = ${JSON.stringify(valeur)};
        c.dispatchEvent(new Event('input', { bubbles: true })); c.dispatchEvent(new Event('change', { bubbles: true })); })()`);
    await attendre(300);
};
const verifier = async (expression, quoi) => { if (!await evaluer(expression)) throw new Error('Raté : ' + quoi); };
const sansDebordement = async ou => {
    const trop = await evaluer(`[...document.querySelectorAll('body *')].filter(e => e.getBoundingClientRect().right > document.documentElement.clientWidth + 1).map(e => e.tagName + '.' + e.className + ' ' + e.textContent.trim().slice(0, 40)).slice(0, 3).join(' | ')`);
    if (trop) throw new Error(`Débordement sur ${ou} : ${trop}`);
};

async function essayerLeJournal() {
    await aller('./');
    await verifier(`document.querySelector('.rappel').innerText.includes('Ta dernière sauvegarde a 5 semaines')`, 'le rappel de sauvegarde');
    await evaluer(`document.querySelector('.rappel').scrollIntoView({ block: 'end' }); window.scrollBy(0, 100)`);
    await attendre(300);
    await photo('rappel');
    await cliquer('Dans un mois');
    await verifier(`!document.querySelector('.rappel')`, 'le report du rappel');

    // Commencer deux envies : les deux se voient. Annuler la seconde n'en laisse qu'une.
    for (let i = 0; i < 2; i++) await cliquer("Je m'y mets");
    await verifier(`document.querySelectorAll('.encours').length === 2`, 'deux activités en cours');
    await cliquer('Annuler');
    await verifier(`document.querySelectorAll('.encours').length === 1`, "l'annulation du départ");
    await cliquer("C'est fait");
    await evaluer(`document.querySelectorAll('dialog[open] .ciel input')[4].click()`);
    await attendre(200);
    await cliquer('Terminer');
    await verifier(`document.querySelectorAll('.encours').length === 0`, "la fin de l'activité");

    await aller('envies');
    await ecrire('input[type=search]', 'EXPO');
    await verifier(`document.querySelectorAll('.page > .liste li').length === 1`, 'la recherche');
    await photo('recherche');
    await ecrire('input[type=search]', 'zzz');
    await verifier(`document.querySelector('.rien')`, 'la recherche sans résultat');

    await aller('bilan');
    await evaluer(`[...document.querySelectorAll('.cible')][3].dispatchEvent(new MouseEvent('click', { bubbles: true }))`);
    await attendre(300);
    await cliquer('Voir ce jour');
    await jusqua(`location.pathname.endsWith('/journal') && !!document.getElementById(location.hash.slice(1))`, 'le jour demandé');
    await attendre(600);
    await verifier(`(y => y > -50 && y < innerHeight)(document.getElementById(location.hash.slice(1)).getBoundingClientRect().top)`, 'le jour demandé est à l\'écran');

    await aller('journal');
    await sansDebordement('journal');
    await photo('journal');
    await cliquer('Ajouter un moment passé');
    await evaluer(`document.querySelectorAll('dialog[open] .ciel input')[1].click()`);
    await ecrire('dialog[open] textarea', 'ajouté après coup');
    await sansDebordement('la feuille du moment');
    await photo('moment');
    await cliquer('Enregistrer');
    await jusqua(`document.querySelector('.mots')?.innerText === 'ajouté après coup'`, 'le moment ajouté');
    await evaluer(`document.querySelector('.mots').closest('button').click()`);
    await attendre(400);
    await ecrire('dialog[open] textarea', 'corrigé');
    await cliquer('Enregistrer');
    await jusqua(`document.querySelector('.mots')?.innerText === 'corrigé'`, 'le moment corrigé');
    await aller('activites');
    await evaluer(`document.querySelector('section:last-of-type button.ligne').click()`);
    await attendre(400);
    await photo('activite');
    await cliquer('Supprimer');
    await cliquer('Annuler');

    await aller('envies#nouvelle');
    await jusqua(`document.querySelector('dialog[open] h2')?.innerText === 'Nouvelle envie' && !location.hash`, 'le raccourci');
    // Comme le ferait le système : un formulaire envoyé à l'adresse de partage, que le mode hors ligne intercepte.
    await dire('Page.setBypassCSP', { enabled: true });
    await aller('./');
    await jusqua(`!!navigator.serviceWorker.controller`, 'le mode hors ligne');
    await evaluer(`(() => { const f = document.createElement('form'); f.method = 'POST'; f.enctype = 'multipart/form-data'; f.action = new URL('partage', document.baseURI);
        for (const [nom, valeur] of [['sujet', 'Expo Miró & co'], ['texte', 'à voir'], ['lien', 'https://exemple.fr/?a=1&b=2']])
            f.append(Object.assign(document.createElement('input'), { name: nom, value: valeur }));
        document.body.append(f); f.submit(); })()`);
    await jusqua(`document.querySelector('dialog[open] input[type=text]')?.value === 'Expo Miró & co'`, 'le nom partagé');
    await verifier(`document.querySelector('dialog[open] textarea').value === 'à voir\\nhttps://exemple.fr/?a=1&b=2' && !location.hash`, 'la note partagée');
    await photo('partage');
    await cliquer('Enregistrer');
    await jusqua(`[...document.querySelectorAll('.liste strong')].some(e => e.innerText === 'Expo Miró & co')`, "l'envie partagée");
    await dire('Page.setBypassCSP', { enabled: false });
    console.log('Journal, corrections, annulations, recherche, rappel, raccourci et partage marchent.');
}

const choisirLeFichier = async fichier => {
    const { root } = await dire('DOM.getDocument');
    const { nodeId } = await dire('DOM.querySelector', { nodeId: root.nodeId, selector: 'input[type=file]' });
    await dire('DOM.setFileInputFiles', { nodeId, files: [resolve(fichier)] });
};
const reprendre = async fichier => {
    await choisirLeFichier(fichier);
    await jusqua(`document.querySelector('.message')?.innerText.startsWith('Sauvegarde reprise')`, 'la reprise du carnet');
};
const message = async texte => jusqua(`document.querySelector('.message span')?.innerText === ${JSON.stringify(texte)}`, `le message « ${texte} »`);
const contient = texte => `document.querySelector('.page').innerText.includes(${JSON.stringify(texte)})`;

async function essayerLeCarnet() {
    // Une date limite se voit, et une date passée se range à part.
    await aller('envies');
    await verifier(contient('Plus que 6 jours'), 'la date limite dans la liste');
    await verifier(contient('Date passée (1)'), 'les envies dont la date est passée');
    await evaluer(`document.querySelector('.filtres summary').click()`);
    await attendre(200);
    await sansDebordement('les dates passées');
    await photo('date-passee');

    // Le même nom sans accent est la même envie.
    await ecrire('.ajout input', "essayer l'ESCALADE");
    await cliquer('Ajouter');
    await message('Elle y est déjà');
    await cliquer('Voir');
    await jusqua(`document.querySelector('dialog[open] input[type=text]')?.value === "Essayer l'escalade"`, "l'envie déjà notée");
    await verifier(`(r => r.bottom <= innerHeight && r.top > 0)([...document.querySelectorAll('dialog[open] button')].find(b => b.innerText === 'Enregistrer').getBoundingClientRect())`, 'Enregistrer sans faire défiler');
    await sansDebordement('la fiche');
    await photo('fiche');
    await evaluer(`document.querySelector('dialog[open] input[type=date]').scrollIntoView({ block: 'center' })`);
    await photo('fiche-date');
    await ecrire('dialog[open] input[type=date]', await evaluer(`new Date(Date.now() + 864e5 * 2).toLocaleDateString('sv')`));
    await cliquer('Enregistrer');
    await jusqua(contient('Plus que 2 jours'), 'la date limite posée');

    // Une envie déjà faite raconte son passé.
    await evaluer(`[...document.querySelectorAll('.liste strong')].find(e => e.innerText === 'Jouer de la guitare').closest('button').click()`);
    await jusqua(`/^Faite \\d+ fois, la dernière .+/.test(document.querySelector('dialog[open] .passe')?.innerText)`, "le passé de l'envie");
    await photo('passe');
    await evaluer(`document.querySelector('dialog[open] [aria-label=Fermer]').click()`);
    await attendre(500);

    await cliquer('Coller une liste');
    await ecrire('dialog[open] textarea', '- Voir la mer\n[x] Déjà fait\n2. Coudre un sac\njouer de la GUITARE');
    await photo('liste');
    await cliquer('Ajouter 3 envies');
    await message('2 envies ajoutées');
    await verifier(contient('Coudre un sac'), 'la liste collée');
    await cliquer('Annuler');
    await jusqua(`!${contient('Coudre un sac')}`, "l'annulation de la liste");

    // La limite borne le jour, et une envie repoussée trois fois pose la question.
    await aller('./');
    await evaluer(`document.querySelectorAll('.ciel input')[3].click()`);
    await attendre(300);
    await evaluer(`document.querySelectorAll('.choix')[1].querySelectorAll('input')[5].click()`);
    for (let i = 0; i < 4 && !await evaluer(contient('Repoussée 3 fois')); i++) await cliquer('Autres idées');
    await verifier(contient('Repoussée 3 fois. Toujours envie ?'), 'la question après trois reports');
    await evaluer(`[...document.querySelectorAll('.suggestion')].find(e => e.innerText.includes('Repoussée')).scrollIntoView({ block: 'center' })`);
    await photo('repoussee');
    await sansDebordement('les suggestions');
    for (let i = 0; i < 4 && !await evaluer(contient("Voir l'expo photo")); i++) await cliquer('Autres idées');
    await verifier(`[...document.querySelectorAll('.suggestion')].find(e => e.innerText.includes("l'expo photo")).innerText.toLowerCase().includes('plus que 6 jours')`, 'la raison de la date limite');
    await evaluer(`[...[...document.querySelectorAll('.suggestion')].find(e => e.innerText.includes("l'expo photo")).querySelectorAll('button')].find(b => b.innerText === 'Planifier').click()`);
    await jusqua(`document.querySelector('dialog[open]')?.innerText.includes("Possible jusqu'au")`, 'la limite en planifiant');
    await photo('planifier');
    await evaluer(`document.querySelector('dialog[open] [aria-label=Fermer]').click()`);
    await attendre(500);

    // Une activité oubliée depuis hier se termine hier.
    const hier = new Date(Date.now() - 26 * 36e5), oubli = join(profil, 'oubli.json'), fiche = { creeLe: hier, modifieLe: hier, supprimee: false, profilId: 'demo-profil' };
    writeFileSync(oubli, JSON.stringify({ format: 'thymos', version: 1, exporteLe: hier, activites: [
        { ...fiche, id: 'oubli', titre: 'Ranger la cave', categorie: 'ChezSoi', etat: 'EnCours', debutLe: hier, humeurAvant: 2 }] }));
    await aller('reglages');
    await reprendre(oubli);
    await aller('activites');
    await cliquer("C'est fait");
    await verifier(`document.querySelector('dialog[open]').innerText.includes('Comment ça allait après ?') && document.querySelectorAll('dialog[open] .choix label').length === 2`, 'la question sur la fin');
    await evaluer(`document.querySelectorAll('dialog[open] .ciel input')[3].click()`);
    await attendre(200);
    await photo('oubli');
    await cliquer('Terminer');
    await message('Noté. Ton humeur est montée.');
    await verifier(`!(document.querySelector('section h2 + h3.jour + ul') ?.previousElementSibling.innerText === "Aujourd'hui" && document.querySelector('h3.jour + ul').innerText.includes('Ranger la cave'))`, "l'activité oubliée rangée à son jour");

    // Une activité libre rejoint la réserve.
    await evaluer(`[...document.querySelectorAll('.liste strong')].find(e => e.innerText === 'Ranger la cave').closest('button').click()`);
    await attendre(400);
    await photo('refaire');
    await cliquer('Envie de recommencer ? La mettre dans tes envies');
    await message('Dans ta réserve');
    await aller('envies');
    await verifier(contient('Ranger la cave'), "l'activité devenue envie");

    await aller('bilan');
    await evaluer(`document.querySelector('.semaine').scrollIntoView({ block: 'center' })`);
    await verifier(`document.querySelectorAll('.semaine circle').length >= 4`, 'la semaine type');
    await sansDebordement('la semaine type');
    await photo('semaine');

    // Le fichier du journal : on lit ce que la page donne à télécharger.
    await aller('journal');
    await evaluer(`(() => { const creer = URL.createObjectURL; URL.createObjectURL = b => { b.text().then(t => window.recu = b.type + '|' + t); return creer(b); }; })()`);
    await cliquer('Emporter');
    await photo('emporter');
    await cliquer('Créer le fichier');
    await jusqua(`window.recu?.startsWith('text/plain|Journal\\nDu ') && window.recu.includes('Ranger la cave (humeur : pas terrible, puis bien)')`, 'le journal en texte');
    console.log('Dates limites, doublons, liste, passé, reports, oubli, semaine type et journal en texte marchent.');
}

const fermer = async () => { await evaluer(`document.querySelector('dialog[open] [aria-label=Fermer]').click()`); await attendre(500); };
const ouvrirLaLigne = async titre => { await evaluer(`[...document.querySelectorAll('.liste strong')].find(e => e.innerText === ${JSON.stringify(titre)}).closest('button').click()`); await attendre(500); };

async function essayerLeSoin() {
    // Un bon moment se rappelle quand ça ne va pas, et seulement là.
    await aller('./');
    await evaluer(`document.querySelectorAll('.ciel input')[3].click()`);
    await attendre(400);
    await verifier(`!document.querySelector('.bon-moment')`, 'pas de rappel quand ça va');
    await evaluer(`document.querySelectorAll('.ciel input')[1].click()`);
    await jusqua(`!!document.querySelector('.bon-moment')`, 'le bon moment');
    await sansDebordement('le bon moment');
    await evaluer(`document.querySelector('.bon-moment').scrollIntoView({ block: 'center' })`);
    await photo('bon-moment');
    await evaluer(`window.avant = document.querySelector('.bon-moment').innerText`);
    await cliquer('Un autre');
    await verifier(`document.querySelector('.bon-moment').innerText !== window.avant`, 'un autre moment');
    await evaluer(`[...document.querySelectorAll('.bon-moment button')].find(b => b.innerText === "Pas aujourd'hui").click()`);
    await jusqua(`!document.querySelector('.bon-moment')`, 'le refus du bon moment');

    // Le rythme se choisit et se lit.
    await aller('envies');
    await verifier(contient('chaque semaine'), 'le rythme dans la liste');
    await ouvrirLaLigne('Jouer de la guitare');
    await cliquerLeChoix('Toutes les 2 semaines');
    await photo('rythme');
    await cliquer('Enregistrer');
    await jusqua(contient('toutes les 2 semaines'), 'le rythme choisi');

    // Une activité prévue se corrige et garde un mot.
    await aller('activites');
    await cliquer('Modifier');
    await ecrire('dialog[open] textarea', 'acheter du https://exemple.fr/safran');
    await photo('prevue');
    await cliquer('Enregistrer');
    await jusqua(`document.querySelector('.activite .note a')?.href === 'https://exemple.fr/safran'`, 'le mot de la prévue');
    await sansDebordement('les activités');
    await ouvrirLaLigne('Jouer de la guitare');
    await cliquer('Envie de recommencer ? Planifier la prochaine fois');
    await cliquer('Demain');
    await jusqua(`document.querySelectorAll('.activite').length === 2`, 'la prochaine fois');

    // Le calendrier mène au jour, et la recherche au mot.
    await aller('journal');
    await evaluer(`document.querySelector('.filtres summary').click()`);
    await attendre(300);
    await evaluer(`document.querySelector('[aria-label="Mois précédent"]').click()`);
    await attendre(300);
    await sansDebordement('le calendrier');
    await photo('calendrier');
    await evaluer(`(() => { const b = document.querySelector('.calendrier-jours button'); window.vise = b.getAttribute('aria-label').split(',')[0]; b.click(); })()`);
    await attendre(700);
    await verifier(`[...document.querySelectorAll('.journee')].some(j => { const y = j.getBoundingClientRect().top; return y > -60 && y < innerHeight && window.vise.toLowerCase().startsWith(j.querySelector('h2').innerText.toLowerCase()); })`, 'le jour du calendrier');
    await ecrire('input[type=search]', 'mal DORMI');
    await verifier(`document.querySelectorAll('.journee').length > 0 && [...document.querySelectorAll('.journee .ligne')].every(l => l.innerText.includes('Mal dormi'))`, 'la recherche du journal');
    await photo('journal-recherche');
    await ecrire('input[type=search]', 'zzz');
    await verifier(contient("Rien dans ton journal n'en parle"), 'la recherche sans résultat');

    // Le clavier d'un téléphone recouvre la page sans la réduire : la feuille doit se poser dessus.
    await aller('envies');
    await ouvrirLaLigne('Jouer de la guitare');
    await evaluer(`(() => { document.querySelector('dialog[open] textarea').focus();
        Object.defineProperty(visualViewport, 'height', { configurable: true, get: () => innerHeight - 330 }); visualViewport.dispatchEvent(new Event('resize')); })()`);
    await attendre(300);
    await photo('clavier');
    await verifier(`(f => f.bottom <= innerHeight - 329 && f.top >= 0)(document.querySelector('dialog[open]').getBoundingClientRect())`, 'la feuille au-dessus du clavier');
    await verifier(`(c => c.bottom <= innerHeight - 329 - 60 && c.top > 0)(document.querySelector('dialog[open] textarea').getBoundingClientRect())`, 'le champ visible au-dessus du clavier');
    await evaluer(`delete visualViewport.height; visualViewport.dispatchEvent(new Event('resize'))`);
    await attendre(200);
    await verifier(`Math.abs(document.querySelector('dialog[open]').getBoundingClientRect().bottom - innerHeight) < 1`, 'la feuille redescendue');
    await fermer();

    // Une sauvegarde protégée se rouvre avec son mot de passe, et pas autrement.
    await aller('reglages');
    await evaluer(`(() => { const creer = URL.createObjectURL; URL.createObjectURL = b => { b.text().then(t => window.recu = t); return creer(b); }; })()`);
    await cliquer('Faire une sauvegarde');
    await evaluer(`document.querySelector('dialog[open] input[type=checkbox]').click()`);
    await attendre(200);
    await ecrire('dialog[open] input[type=password]', 'court');
    await verifier(`[...document.querySelectorAll('dialog[open] button')].find(b => b.innerText === 'Créer le fichier').disabled`, 'le mot de passe trop court');
    await ecrire('dialog[open] input[type=password]', 'été à la mer');
    await sansDebordement('la sauvegarde');
    await photo('protegee');
    await cliquer('Créer le fichier');
    await jusqua(`!!window.recu`, 'le fichier protégé');
    const recu = await evaluer(`window.recu`);
    if (/Alix|guitare|humeur/i.test(recu) || JSON.parse(recu).format !== 'lubie-protegee') throw new Error('Raté : le fichier protégé se lit');
    const bon = join(profil, 'protegee.json'), abime = join(profil, 'abimee.json');
    writeFileSync(bon, recu);
    const casse = JSON.parse(recu);
    casse.donnees = (casse.donnees[0] === 'A' ? 'B' : 'A') + casse.donnees.slice(1);
    writeFileSync(abime, JSON.stringify(casse));
    await cliquer('Tout effacer');
    await evaluer(`document.querySelector('dialog[open] button.danger').click()`);
    await message('Tout est effacé');
    const ouvrirAvec = async (fichier, mot) => {
        await choisirLeFichier(fichier);
        await ecrire('dialog[open] input[type=password]', mot);
        await cliquer('Ouvrir');
    };
    await ouvrirAvec(bon, 'été à la meR');
    await jusqua(`!!document.querySelector('dialog[open] [role=alert]')`, 'le refus du mauvais mot de passe');
    await photo('refus');
    await fermer();
    await ouvrirAvec(abime, 'été à la mer');
    await jusqua(`!!document.querySelector('dialog[open] [role=alert]')`, 'le refus du fichier abîmé');
    await fermer();
    // Le même mot de passe, avec les accents tapés en deux signes.
    await ouvrirAvec(bon, 'été à la mer'.normalize('NFD'));
    await jusqua(`document.querySelector('.message')?.innerText.startsWith('Sauvegarde reprise')`, 'la reprise de la sauvegarde protégée');
    await aller('envies');
    await verifier(contient('Jouer de la guitare') + ` && ` + contient('toutes les 2 semaines'), 'le carnet revenu');
    console.log('Bon moment, rythme, prévues, calendrier, recherche du journal et sauvegarde protégée marchent.');
}

async function essayerLeNeuf() {
    // Ce qui joue sur l'humeur se dit, se relit et se retrouve.
    await aller('./');
    await verifier(`!document.querySelector('.page').innerText.includes('Lubie a changé')`, 'rien de nouveau dans un carnet neuf');
    await evaluer(`document.querySelectorAll('.ciel input')[1].click()`);
    await cliquer('Dire ce qui joue');
    await cliquerLeChoix('Sommeil');
    await cliquerLeChoix('Actualité');
    await ecrire('.mot textarea', 'nuit hachée');
    await sansDebordement('les causes');
    await evaluer(`document.querySelector('.mot').scrollIntoView({ block: 'center' })`);
    await photo('causes');
    await cliquer('Garder');
    await jusqua(`document.querySelector('.note-humeur')?.innerText === 'Sommeil, actualité «\\u00a0nuit hachée\\u00a0»'`, 'les causes notées');
    await aller('journal');
    await verifier(`document.querySelector('.journee .ligne').innerText.includes('sommeil, actualité')`, 'les causes au journal');
    await evaluer(`document.querySelector('.journee .ligne').click()`);
    await attendre(500);
    await verifier(`document.querySelectorAll('dialog[open] input[type=checkbox]:checked').length === 2`, 'les causes dans la feuille');
    await cliquerLeChoix('Actualité');
    await cliquer('Enregistrer');
    await jusqua(`!document.querySelector('.journee .ligne').innerText.includes('actualité')`, 'la cause retirée');

    // Le bilan raconte et compare.
    await aller('bilan');
    await verifier(`/En bref\\s+Ton humeur [^\\n]+30 jours d'avant/.test(document.querySelector('.page').innerText) || ${contient('Ton plus beau jour')}`, 'le récit');
    await verifier(`[...document.querySelectorAll('h2')].some(h => h.innerText === 'Ce qui joue') && ${contient('Sommeil')}`, 'le poids des causes');
    await photo('en-bref');
    await evaluer(`[...document.querySelectorAll('h2')].find(h => h.innerText === 'Ce qui joue').scrollIntoView({ block: 'start' })`);
    await photo('ce-qui-joue');

    // Un champ réécrit pendant qu'on y tape perd des lettres sur Android, où la page et le programme ne s'attendent pas.
    const taper = async (champ, texte) => {
        await evaluer(`(() => { const c = document.querySelector(${JSON.stringify(champ)}), v = Object.getOwnPropertyDescriptor(Object.getPrototypeOf(c), 'value'); window.reecrit = 0;
            Object.defineProperty(c, 'value', { configurable: true, get() { return v.get.call(this); }, set(x) { window.reecrit++; v.set.call(this, x); } }); c.focus(); })()`);
        for (const lettre of texte) await dire('Input.insertText', { text: lettre });
        await attendre(200);
        await verifier(`document.querySelector(${JSON.stringify(champ)}).value === ${JSON.stringify(texte)}`, `le texte tapé dans ${champ}`);
        const fois = await evaluer('window.reecrit');
        if (fois) throw new Error(`Raté : ${champ} réécrit ${fois} fois pour ${texte.length} lettres`);
    };
    await aller('envies');
    await taper('.ajout input', 'Goûter au jardin');
    await cliquer('Ajouter');
    await message('Envie notée');
    // Vidé par l'appli, donc écrit une fois : la preuve que le compteur compte.
    await verifier(`window.reecrit === 1`, 'le compteur de réécritures');
    await verifier(`document.querySelector('.ajout input').value === '' && document.querySelector('.ajout button').disabled`, 'le champ vidé après l\'ajout');
    await taper('.ajout input', 'Goûter');
    await taper('input[type=search]', 'gouter');
    await verifier(`document.querySelectorAll('.page > .liste li').length === 1`, 'la recherche tapée');
    await cliquer('Coller une liste');
    await taper('dialog[open] textarea', 'un');
    await fermer();
    await aller('journal');
    await taper('input[type=search]', 'hachée');
    await aller('reglages');
    await cliquer('Faire une sauvegarde');
    await evaluer(`document.querySelector('dialog[open] input[type=checkbox]').click()`);
    await attendre(200);
    await taper('dialog[open] input[type=password]', 'une phrase');
    await evaluer(`document.querySelectorAll('dialog[open] input[type=checkbox]')[1].click()`);
    await jusqua(`document.querySelector('dialog[open] input[type=text]')?.value === 'une phrase'`, 'le mot de passe montré');
    await fermer();

    // Le premier pas se note, puis se rappelle.
    await aller('envies');
    await ouvrirLaLigne('Jouer de la guitare');
    await evaluer(`(() => { const c = [...document.querySelectorAll('dialog[open] .champ')].find(l => l.innerText.startsWith('Par quoi commencer')).querySelector('input'); c.value = 'Sortir la guitare'; c.dispatchEvent(new Event('change', { bubbles: true })); })()`);
    await photo('premier-pas');
    await cliquer('Enregistrer');
    await aller('./');
    for (let i = 0; i < 4 && !await evaluer(contient('Pour commencer : sortir la guitare')); i++) await cliquer('Autres idées');
    await verifier(contient('Pour commencer : sortir la guitare'), 'le premier pas proposé');
    await evaluer(`[...document.querySelectorAll('.suggestion')].find(e => e.innerText.includes('Pour commencer')).scrollIntoView({ block: 'center' })`);
    await photo('commencer');

    // Les réglages d'une version d'avant : les nouveautés se montrent, une seule fois.
    await evaluer(`new Promise(fini => { const o = indexedDB.open('thymos'); o.onsuccess = () => { const t = o.result.transaction('fiches', 'readwrite').objectStore('fiches');
        t.get(['reglages', 'local']).onsuccess = e => { const f = e.target.result, r = JSON.parse(f.json); delete r.versionVue; f.json = JSON.stringify(r); t.put(f).onsuccess = () => { o.result.close(); fini(); }; }; }; })`);
    await aller('./');
    await jusqua(contient('Lubie a changé'), "l'annonce des nouveautés");
    await evaluer(`[...document.querySelectorAll('.rappel')].at(-1).scrollIntoView({ block: 'center' })`);
    await photo('a-change');
    await cliquer('Voir');
    await verifier(`document.querySelectorAll('dialog[open] .nouveautes li').length >= 3`, 'la liste des nouveautés');
    await photo('nouveautes');
    await cliquer('Compris');
    await aller('./');
    await verifier(`!${contient('Lubie a changé')}`, 'les nouveautés dites une seule fois');

    // Petit écran, puis grands caractères, dans les deux thèmes : rien ne dépasse.
    const pages = [['./', 'maintenant'], ['envies', 'envies'], ['activites', 'activites'], ['bilan', 'bilan'], ['journal', 'journal'], ['reglages', 'reglages']];
    for (const [nom, largeur, taille, habit] of [['petit', 320, 100, 'light'], ['grand', 360, 130, 'dark']]) {
        await dire('Emulation.setDeviceMetricsOverride', { width: largeur, height: 700, deviceScaleFactor: 2, mobile: true });
        await theme(habit);
        for (const [page, titre] of pages) {
            await aller(page);
            await evaluer(`document.documentElement.style.fontSize = '${taille}%'; document.querySelectorAll('details').forEach(d => d.open = true)`);
            await attendre(300);
            await sansDebordement(`${titre} (${nom})`);
            await verifier(`[...document.querySelectorAll('.ligne > :first-child')].every(e => e.offsetWidth === 0 || e.offsetWidth >= 110)`, `un titre écrasé sur ${titre} (${nom})`);
            await verifier(`[...document.querySelectorAll('.effets td')].every(e => e.offsetWidth === 0 || e.scrollWidth <= e.clientWidth + 1)`, `un chiffre coupé sur ${titre} (${nom})`);
            const hauteur = await evaluer(`Math.min(document.documentElement.scrollHeight, 3200)`);
            writeFileSync(join(dossier, `${nom}-${titre}.png`), Buffer.from((await dire('Page.captureScreenshot', { captureBeyondViewport: true, clip: { x: 0, y: 0, width: largeur, height: hauteur, scale: 1 } })).data, 'base64'));
        }
        await aller('envies');
        await evaluer(`document.documentElement.style.fontSize = '${taille}%'`);
        await ouvrirLaLigne('Jouer de la guitare');
        await sansDebordement(`la fiche (${nom})`);
        await photo(nom + '-fiche');
        await fermer();
    }
    await dire('Emulation.setDeviceMetricsOverride', { width: 390, height: 844, deviceScaleFactor: 2, mobile: true });
    await theme('light');
    console.log('Causes, récit, premier pas, nouveautés, petit écran et grands caractères marchent.');
}
const cliquerLeChoix = async nom => { await evaluer(`[...document.querySelectorAll('.choix label')].find(l => l.innerText === ${JSON.stringify(nom)}).querySelector('input').click()`); await attendre(300); };

let code = 0;
try {
    for (const domaine of ['Page', 'Runtime', 'Log', 'DOM', 'Network']) await dire(domaine + '.enable');
    await dire('Emulation.setDeviceMetricsOverride', { width: 390, height: 844, deviceScaleFactor: 2, mobile: true });
    await theme('light');
    await aller('reglages');
    await reprendre(demo);

    if (faire('ecrans')) {
    await aller('./');
    await evaluer(`document.querySelectorAll('.ciel input')[3].click()`);
    await attendre(300);
    await evaluer(`document.querySelectorAll('.choix')[0].querySelectorAll('input')[1].click()`);
    await attendre(700);
    await photo('maintenant');
    await evaluer(`document.querySelector('.suggestions').scrollIntoView({ block: 'start' }); window.scrollBy(0, -90)`);
    await attendre(300);
    await photo('suggestions');
    for (const page of ['envies', 'activites', 'bilan']) { await aller(page); await photo(page); }
    await theme('dark');
    await aller('./');
    await photo('maintenant-sombre');
    await aller('bilan');
    await photo('bilan-sombre');
    await theme('light');
    }
    if (faire('carnet')) await essayerLeCarnet();
    if (faire('journal')) await essayerLeJournal();
    if (faire('soin')) await essayerLeSoin();
    if (faire('neuf')) await essayerLeNeuf();
    if (faire('ecrans')) {
    await dire('Emulation.setDeviceMetricsOverride', { width: 1280, height: 800, deviceScaleFactor: 1, mobile: false });
    await attendre(300);
    await photo('grand-ecran');

    await jusqua(`navigator.serviceWorker.ready.then(r => !!r.active)`, 'le mode hors ligne');
    await aller('./');
    await dire('Network.emulateNetworkConditions', { offline: true, latency: 0, downloadThroughput: 0, uploadThroughput: 0 });
    const servi = await evaluer(`!!navigator.serviceWorker.controller`);
    await aller('envies');
    const envies = await evaluer(`document.querySelectorAll('.liste li').length`);
    if (!servi || !envies) throw new Error(`hors ligne : servi ${servi}, ${envies} envies`);
    console.log(`Hors ligne, l'appli s'ouvre et montre ${envies} envies.`);
    }
    if (erreurs.length) throw new Error('Erreurs dans la page :\n' + erreurs.join('\n'));
    console.log('Aucune erreur dans la page.');
} catch (e) { console.error(e.message, erreurs); await photo('echec-' + (partie ?? 'tout')).catch(() => { }); code = 1; }
fil.close();
chrome.kill();
await attendre(1000);
try { rmSync(profil, { recursive: true, force: true, maxRetries: 5 }); } catch { }
process.exit(code);
