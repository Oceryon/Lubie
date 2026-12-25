// Ouvre Thymos dans un Chrome sans fenêtre, reprend le carnet d'exemple, photographie chaque écran,
// puis coupe le réseau pour vérifier que l'appli s'ouvre toujours.
//   node outils/captures.mjs <adresse> <demo.json> <dossier>
import { spawn } from 'node:child_process';
import { existsSync, mkdtempSync, writeFileSync, mkdirSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join, resolve } from 'node:path';

const [adresse, demo, dossier] = process.argv.slice(2);
mkdirSync(dossier, { recursive: true });
const profil = mkdtempSync(join(tmpdir(), 'thymos-'));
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

let code = 0;
try {
    for (const domaine of ['Page', 'Runtime', 'Log', 'DOM', 'Network']) await dire(domaine + '.enable');
    await dire('Emulation.setDeviceMetricsOverride', { width: 390, height: 844, deviceScaleFactor: 2, mobile: true });
    await theme('light');
    await aller('reglages');
    const { root } = await dire('DOM.getDocument');
    const { nodeId } = await dire('DOM.querySelector', { nodeId: root.nodeId, selector: 'input[type=file]' });
    await dire('DOM.setFileInputFiles', { nodeId, files: [resolve(demo)] });
    await jusqua(`document.querySelector('.message')?.innerText.startsWith('Sauvegarde reprise')`, 'la reprise du carnet');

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
    if (erreurs.length) throw new Error('Erreurs dans la page :\n' + erreurs.join('\n'));
    console.log('Aucune erreur dans la page.');
} catch (e) { console.error(e.message, erreurs); code = 1; }
fil.close();
chrome.kill();
await attendre(1000);
try { rmSync(profil, { recursive: true, force: true, maxRetries: 5 }); } catch { }
process.exit(code);
