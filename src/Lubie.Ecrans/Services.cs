using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Lubie.Coeur;

namespace Lubie.Ecrans;

/// <summary>Ce qui change entre le navigateur et le téléphone.</summary>
public interface IAppareil
{
    /// <summary>Où dorment les données, dit à la personne.</summary>
    string OuSontLesDonnees { get; }
    /// <summary>Remet un fichier à la personne : téléchargement ou menu de partage.</summary>
    Task Remettre(string nom, string contenu, string type, string titre);
    /// <summary>Efface les fichiers déjà remis dont l'appareil a gardé une copie.</summary>
    void Oublier() { }
    /// <summary>Accorde ce qui entoure la page, barres du téléphone comprises.</summary>
    void SuivreLeTheme(Theme theme) { }
    /// <summary>Ce qui menace le carnet sur cet appareil, dit à la personne ; vide si rien ne le menace.</summary>
    Task<string?> MiseEnGarde() => Task.FromResult<string?>(null);
    /// <summary>Ce qui met Lubie à jour ; absent là où l'appareil s'en charge, comme un navigateur.</summary>
    MiseAJour? Versions => null;
    /// <summary>Vrai si l'écran d'accueil peut recevoir de quoi noter son humeur d'un appui.</summary>
    bool SaitPoserLesSoleils => false;
    /// <summary>Propose de les y poser ; faux si l'écran d'accueil refuse.</summary>
    Task<bool> PoserLesSoleils() => Task.FromResult(false);
}

/// <summary>
/// Une adresse de l'appli demandée de l'extérieur (texte partagé, raccourci de l'icône).
/// Elle attend que le carnet soit ouvert, puis ne sert qu'une fois.
/// </summary>
public sealed class Demandes
{
    private string? _adresse;

    public event Action? Change;

    public void Aller(string adresse)
    {
        _adresse = adresse;
        Change?.Invoke();
    }

    private object? _page;

    /// <summary>
    /// La page qui vient de s'ouvrir est désormais la seule servie. Android recrée l'écran quand la taille du texte ou la langue
    /// change, et l'ancienne page, qu'on ne voit plus, prendrait l'adresse pour elle.
    /// </summary>
    public void Servir(object page) => _page = page;

    public string? Prendre(object page) => page == _page ? Interlocked.Exchange(ref _adresse, null) : null;

    /// <summary>Ce qui suit le dièse, pour un écran déjà affiché : Blazor ne prévient pas la page quand seul le dièse change.</summary>
    public event Action<string>? SurPlace;

    public void FaireSurPlace(string demande) => SurPlace?.Invoke(demande);
}

/// <summary>Les feuilles ouvertes, pour que le téléphone puisse fermer la dernière quand on appuie sur retour.</summary>
public sealed class Feuilles
{
    private readonly List<Func<Task>> _fermetures = [];

    public bool Ouverte => _fermetures.Count > 0;

    public void Poser(Func<Task> fermer)
    {
        Retirer(fermer);
        _fermetures.Add(fermer);
    }

    public void Retirer(Func<Task> fermer) => _fermetures.Remove(fermer);

    public Task FermerLaDerniere() => _fermetures.LastOrDefault()?.Invoke() ?? Task.CompletedTask;
}

/// <summary>Le petit message du bas, avec de quoi revenir en arrière.</summary>
public sealed class Messages
{
    private int _numero;

    public event Action? Change;
    public string? Texte { get; private set; }
    public string? Action { get; private set; }
    private Func<Task>? _faire;

    public void Dire(string texte, string? action = null, Func<Task>? faire = null)
    {
        (Texte, Action, _faire) = (texte, action, faire);
        _ = Oublier(++_numero, action is null ? 3500 : 7000);
        Change?.Invoke();
    }

    public async Task Faire()
    {
        var faire = _faire;
        Fermer();
        if (faire is not null) await faire();
    }

    public void Fermer()
    {
        _numero++;
        (Texte, Action, _faire) = (null, null, null);
        Change?.Invoke();
    }

    private async Task Oublier(int numero, int delai)
    {
        await Task.Delay(delai);
        if (numero == _numero) Fermer();
    }
}

/// <summary>Les choix de l'écran « Maintenant », gardés tant que l'appli est ouverte.</summary>
public sealed class Moment
{
    public int Minutes { get; set; } = 60;
    public Lieu Lieu { get; set; }
    public Compagnie Compagnie { get; set; }
    public bool Gratuit { get; set; }
    public HashSet<string> DejaVues { get; } = [];
    /// <summary>Un mot sur l'humeur est en train de s'écrire.</summary>
    public bool Ecrit { get; set; }
    /// <summary>Le jour où la personne n'a pas voulu qu'on lui rappelle un bon moment.</summary>
    public DateOnly? SansBonMoment { get; set; }
}

/// <summary>Le pont vers lubie.js.</summary>
public sealed class Script(IJSRuntime js) : IAsyncDisposable
{
    private Task<IJSObjectReference>? _module;
    private Task<IJSObjectReference> Module => _module ??= js.InvokeAsync<IJSObjectReference>("import", "./_content/Lubie.Ecrans/lubie.js").AsTask();

    public async Task Appeler(string fonction, params object?[] arguments) => await (await Module).InvokeVoidAsync(fonction, arguments);

    public async Task<T> Demander<T>(string fonction, params object?[] arguments) => await (await Module).InvokeAsync<T>(fonction, arguments);

    public async ValueTask DisposeAsync()
    {
        try { if (_module is not null) await (await _module).DisposeAsync(); }
        catch (JSDisconnectedException) { }
    }
}

/// <summary>Un écran qui se redessine quand le carnet change.</summary>
public abstract class Ecran : ComponentBase, IDisposable
{
    [Inject] protected Carnet Carnet { get; set; } = null!;
    [Inject] protected Messages Messages { get; set; } = null!;

    protected override void OnInitialized() => Carnet.Change += Redessiner;

    private void Redessiner() => InvokeAsync(StateHasChanged);

    public virtual void Dispose()
    {
        Carnet.Change -= Redessiner;
        GC.SuppressFinalize(this);
    }

    /// <summary>La forme qu'attendent les champs de date.</summary>
    protected static string Iso(DateOnly jour) => jour.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Supprime tout de suite et propose de revenir en arrière.</summary>
    protected async Task Supprimer(FicheDeProfil fiche, string message)
    {
        var annuler = await Carnet.Supprimer(fiche);
        Messages.Dire(message, "Annuler", annuler);
    }
}

public static class Installation
{
    /// <summary>
    /// Tout ce que les écrans attendent ; l'hôte ajoute son IStockage et son IAppareil.
    /// Le carnet est unique dans l'appli : la page web d'Android peut se charger deux fois au premier lancement,
    /// et deux carnets ouverts en même temps créeraient chacun leur profil. Les messages de même : dits dans la page
    /// abandonnée, personne ne les lirait.
    /// </summary>
    public static IServiceCollection AjouterLubie(this IServiceCollection services) => services
        .AddSingleton(TimeProvider.System)
        .AddSingleton<Carnet>()
        .AddSingleton<Messages>()
        .AddSingleton<Moment>()
        .AddSingleton<Demandes>()
        .AddSingleton<Feuilles>()
        .AddScoped<Script>();
}
