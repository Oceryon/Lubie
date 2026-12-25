Blazor.start({ applicationCulture: 'fr-FR' });

// Une nouvelle version s'installe en silence, puis se propose.
if ('serviceWorker' in navigator) {
    const dejaServie = !!navigator.serviceWorker.controller;
    navigator.serviceWorker.register('service-worker.js', { updateViaCache: 'none' }).then(suivi => {
        const proposer = prete => {
            if (!prete || !dejaServie || document.getElementById('nouvelle-version')) return;
            const bandeau = document.createElement('div');
            bandeau.id = 'nouvelle-version';
            bandeau.className = 'message-zone';
            bandeau.innerHTML = '<div class="message"><span>Nouvelle version prête</span><button type="button">Mettre à jour</button></div>';
            bandeau.querySelector('button').onclick = () => prete.postMessage('prendre-la-suite');
            document.body.append(bandeau);
        };
        proposer(suivi.waiting);
        suivi.addEventListener('updatefound', () => {
            const arrivante = suivi.installing;
            arrivante?.addEventListener('statechange', () => { if (arrivante.state === 'installed') proposer(arrivante); });
        });
    }).catch(() => { }); // Sans lui, Thymos marche quand même, mais demande le réseau pour s'ouvrir.
    navigator.serviceWorker.addEventListener('controllerchange', () => { if (dejaServie) location.reload(); });
}
