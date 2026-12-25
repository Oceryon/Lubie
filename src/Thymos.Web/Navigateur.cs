using Microsoft.JSInterop;
using Thymos.Coeur;
using Thymos.Ecrans;

namespace Thymos.Web;

/// <summary>Le carnet dans la base IndexedDB du navigateur.</summary>
internal sealed class StockageIndexedDb(IJSRuntime js) : IStockage
{
    private Task<IJSObjectReference>? _module;
    private Task<IJSObjectReference> Module => _module ??= js.InvokeAsync<IJSObjectReference>("import", "./stockage.js").AsTask();

    // Des tableaux de textes, pas des objets : la publication retire les types que seul le script connaît.
    public async Task<IReadOnlyList<Ligne>> LireTout() =>
        [.. (await (await Module).InvokeAsync<string[][]>("lireTout")).Select(l => new Ligne(l[0], l[1], l[2]))];

    public Task Ecrire(IReadOnlyList<Ligne> lignes) => Ecrire(lignes, vider: false);
    public Task Remplacer(IReadOnlyList<Ligne> lignes) => Ecrire(lignes, vider: true);

    private async Task Ecrire(IReadOnlyList<Ligne> lignes, bool vider) =>
        await (await Module).InvokeVoidAsync("ecrire", lignes.Select(l => new[] { l.Genre, l.Id, l.Json }).ToArray(), vider);
}

internal sealed class Navigateur(Script script) : IAppareil
{
    public string OuSontLesDonnees => "Tout reste dans ce navigateur, sur cet appareil. Vider les données du site efface le carnet.";
    public Task Remettre(string nom, string contenu) => script.Appeler("telecharger", nom, contenu);
}
