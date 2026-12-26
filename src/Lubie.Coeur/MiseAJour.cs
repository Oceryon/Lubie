using System.Buffers;
using System.Net;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace Lubie.Coeur;

/// <summary>Ce que l'appareil sait faire d'une nouvelle version, et ce qu'il retient des choix de la personne.</summary>
public interface IInstallateur
{
    /// <summary>La personne veut que Lubie se mette à jour seule.</summary>
    bool Voulue { get; set; }
    /// <summary>L'accord d'Android lui a déjà été proposé.</summary>
    bool Proposee { get; set; }
    /// <summary>La version que cet appareil n'installe pas sans qu'on la confirme.</summary>
    string AConfirmer { get; set; }
    /// <summary>L'appareil accepte que Lubie installe une version.</summary>
    bool Autorise { get; }
    /// <summary>La connexion est de celles qu'un forfait limite.</summary>
    bool DonneesComptees { get; }
    void DemanderLAccord();
    void Installer(string fichier);
    /// <summary>Revient quand Lubie sera quittée depuis quelques minutes.</summary>
    void InstallerPlusTard();
}

/// <summary>
/// Cherche, télécharge et fait installer les nouvelles versions. C'est le seul endroit de Lubie qui parle à Internet, et il ne connaît
/// pas le carnet : il ne reçoit qu'un numéro de version et un dossier. Il ne joint que GitHub, sans rien lui dire d'autre que « Lubie ».
/// </summary>
/// <param name="reseau">Ne doit pas suivre les renvois de lui-même : chaque adresse est vérifiée ici.</param>
/// <param name="occupee">Vrai quand remplacer Lubie ferait perdre une saisie en cours.</param>
public sealed partial class MiseAJour(IInstallateur installateur, HttpMessageHandler reseau, string dossier, string version, TimeProvider horloge, Func<bool> occupee)
{
    public const string Publications = "https://github.com/Oceryon/Lubie/releases/";
    private const long TailleMaximum = 200 * 1024 * 1024;
    private static readonly TimeSpan Repit = TimeSpan.FromMinutes(10);

    private readonly HttpClient _client = new(reseau, false) { Timeout = TimeSpan.FromSeconds(20) };
    private readonly SemaphoreSlim _tour = new(1);
    // En mémoire seulement : retenue d'un lancement à l'autre, elle cacherait une version sortie depuis.
    private DateTimeOffset _cherchee, _installation;
    private string _empreinte = "";

    public event Action? Change;
    /// <summary>Quelque chose à dire à la personne, qui regarde l'écran.</summary>
    public event Action<string>? Dit;

    public IInstallateur Installateur => installateur;
    /// <summary>Le numéro d'une version plus récente que celle-ci.</summary>
    public string? Nouvelle { get; private set; }
    /// <summary>Où en est son téléchargement, en pour cent.</summary>
    public int? Avance { get; private set; }
    public bool Prete => Nouvelle is { } v && File.Exists(Fichier(v));
    public bool AConfirmer => Nouvelle is not null && installateur.AConfirmer == Nouvelle;
    /// <summary>L'appareil remplace Lubie. Sans réponse après une minute, c'est qu'il ne l'a pas fait.</summary>
    public bool SInstalle => horloge.GetUtcNow() - _installation < TimeSpan.FromMinutes(1);
    /// <summary>Quelqu'un regarde Lubie : elle ne se remplace pas sous ses yeux.</summary>
    public bool Visible { get; private set; }

    /// <summary>Lubie vient à l'écran, ou le quitte.</summary>
    public void Montrer(bool visible)
    {
        Visible = visible;
        if (!visible) { InstallerBientot(); return; }
        // L'accord d'Android a pu être donné ou repris entre-temps.
        Change?.Invoke();
        _ = Chercher(false);
    }

    /// <summary>Regarde s'il existe une version plus récente. De soi-même, pas plus d'une fois toutes les dix minutes.</summary>
    /// <returns>Ce qu'il faut en dire à qui l'a demandé.</returns>
    public async Task<string> Chercher(bool demandee)
    {
        if (!demandee && (!installateur.Voulue || horloge.GetUtcNow() - _cherchee < Repit)) { Preparer(); return ""; }
        await _tour.WaitAsync();
        try
        {
            var (neuve, empreinte) = await Task.Run(Derniere);
            _cherchee = horloge.GetUtcNow();
            (Nouvelle, _empreinte) = (neuve, empreinte);
            Ranger();
        }
        // Un échec n'est pas une recherche : la suivante n'attendra pas.
        catch (Exception e) when (Panne(e)) { return "GitHub ne répond pas. Réessaie plus tard."; }
        finally { _tour.Release(); }
        Change?.Invoke();
        Preparer();
        return Nouvelle is { } v ? $"Lubie {v} est disponible." : "Tu as la dernière version.";
    }

    /// <summary>Selon la panne, Android lève ses propres exceptions : aucune ne doit arriver jusqu'à l'écran.</summary>
    private static bool Panne(Exception e) => e is not OutOfMemoryException;

    [GeneratedRegex(@"/releases/tag/v(\d{1,4}\.\d{1,4}\.\d{1,4})$")]
    private static partial Regex Etiquette();

    /// <summary>
    /// Par les pages de GitHub et non par son guichet pour programmes, qui ne répond que soixante fois par heure à une même adresse,
    /// que des milliers de téléphones partagent en données mobiles.
    /// </summary>
    private async Task<(string?, string)> Derniere()
    {
        // « latest » renvoie vers la page de la dernière version, qui porte son numéro.
        using var page = await _client.SendAsync(Demande(HttpMethod.Head, new(Publications + "latest")));
        if (Etiquette().Match(page.Headers.Location?.ToString() ?? "") is not { Success: true } lue) throw new HttpRequestException($"Réponse inattendue de GitHub : {(int)page.StatusCode}");
        var v = lue.Groups[1].Value;
        if (!Version.TryParse(version, out var ici) || Version.Parse(v) <= ici) return (null, "");
        using var reponse = await Suivre($"{Publications}download/v{v}/Lubie-{v}.apk.sha256", default);
        // Entre la sortie d'une version et l'arrivée de ses fichiers, il peut se passer un moment : elle attendra la prochaine fois.
        if (reponse.StatusCode == HttpStatusCode.NotFound) return (null, "");
        var empreinte = (await reponse.EnsureSuccessStatusCode().Content.ReadAsStringAsync()).Trim().Split(' ')[0].ToLowerInvariant();
        return empreinte.Length == 64 ? (v, empreinte) : throw new InvalidDataException("Empreinte illisible");
    }

    private static HttpRequestMessage Demande(HttpMethod methode, Uri adresse)
    {
        if (adresse.Scheme != Uri.UriSchemeHttps || adresse.Host != "github.com" && !adresse.Host.EndsWith(".githubusercontent.com", StringComparison.Ordinal))
            throw new HttpRequestException($"Adresse refusée : {adresse.Host}");
        var demande = new HttpRequestMessage(methode, adresse);
        demande.Headers.UserAgent.ParseAdd("Lubie");
        return demande;
    }

    private async Task<HttpResponseMessage> Suivre(string adresse, CancellationToken arret)
    {
        var ou = new Uri(adresse);
        for (var renvois = 0; renvois < 5; renvois++)
        {
            var reponse = await _client.SendAsync(Demande(HttpMethod.Get, ou), HttpCompletionOption.ResponseHeadersRead, arret);
            if ((int)reponse.StatusCode is < 300 or >= 400 || reponse.Headers.Location is not { } vers) return reponse;
            reponse.Dispose();
            ou = new Uri(ou, vers);
        }
        throw new HttpRequestException("Trop de renvois");
    }

    private string Fichier(string v) => Path.Combine(dossier, v, "Lubie.apk");

    /// <summary>Efface les fichiers des versions installées ou dépassées.</summary>
    private void Ranger()
    {
        if (!Directory.Exists(dossier)) return;
        foreach (var d in Directory.GetDirectories(dossier).Where(d => Path.GetFileName(d) != Nouvelle))
        {
            try { Directory.Delete(d, true); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // La prochaine recherche recommencera.
        }
    }

    /// <summary>Télécharge d'avance, sans le demander : en Wi-Fi, et si l'appareil laisse Lubie s'installer.</summary>
    private void Preparer()
    {
        if (installateur.Voulue && installateur.Autorise && Nouvelle is not null && !Prete && !installateur.DonneesComptees) _ = Telecharger(default);
    }

    /// <returns>Ce qui l'a empêché, ou null.</returns>
    private async Task<string?> Telecharger(CancellationToken arret)
    {
        await _tour.WaitAsync(CancellationToken.None);
        try
        {
            if (Nouvelle is not { } v || Prete) return null;
            Avancer(0);
            await Task.Run(() => Prendre(v, arret), CancellationToken.None);
            return null;
        }
        catch (Exception e) when (Panne(e)) { return e is InvalidDataException ? e.Message : "GitHub ne répond pas. Réessaie plus tard."; }
        finally
        {
            _tour.Release();
            Avancer(null);
            // Lubie a pu être quittée pendant ce temps.
            if (!Visible) InstallerBientot();
        }
    }

    private void Avancer(int? part)
    {
        if (part == Avance) return;
        Avance = part;
        Change?.Invoke();
    }

    /// <summary>Le fichier ne prend son nom qu'une fois entier et conforme à l'empreinte publiée.</summary>
    private async Task Prendre(string v, CancellationToken arret)
    {
        using var delai = CancellationTokenSource.CreateLinkedTokenSource(arret);
        delai.CancelAfter(TimeSpan.FromMinutes(15));
        using var reponse = await Suivre($"{Publications}download/v{v}/Lubie-{v}.apk", delai.Token);
        var total = reponse.EnsureSuccessStatusCode().Content.Headers.ContentLength ?? 0;
        var (fichier, partiel) = (Fichier(v), Fichier(v) + ".partiel");
        Directory.CreateDirectory(Path.GetDirectoryName(fichier)!);
        var morceau = ArrayPool<byte>.Shared.Rent(81920);
        try
        {
            using var empreinte = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            long recus = 0;
            await using (var entree = await reponse.Content.ReadAsStreamAsync(delai.Token))
            await using (var sortie = File.Create(partiel))
            {
                for (int lus; (lus = await entree.ReadAsync(morceau, delai.Token)) > 0;)
                {
                    if ((recus += lus) > TailleMaximum) throw new InvalidDataException("La nouvelle version est bien trop grosse. Elle n'a pas été gardée.");
                    empreinte.AppendData(morceau, 0, lus);
                    await sortie.WriteAsync(morceau.AsMemory(0, lus), delai.Token);
                    if (total > 0) Avancer((int)Math.Min(100, recus * 100 / total));
                }
            }
            if (Convert.ToHexStringLower(empreinte.GetHashAndReset()) != _empreinte) throw new InvalidDataException("La nouvelle version est arrivée abîmée. Elle n'a pas été gardée.");
            File.Move(partiel, fichier, true);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(morceau);
            File.Delete(partiel);
        }
    }

    private void InstallerBientot()
    {
        if (installateur.Voulue && installateur.Autorise && Prete && !AConfirmer) installateur.InstallerPlusTard();
    }

    /// <summary>L'appareil réveille Lubie pour cela, une fois par jour ou peu après qu'on l'a quittée : chercher, télécharger, installer.</summary>
    /// <returns>Faux s'il faut revenir plus tard.</returns>
    public async Task<bool> SeMettreAJour(CancellationToken arret)
    {
        if (!installateur.Voulue || !installateur.Autorise || Visible) return true;
        await Chercher(false);
        if (Nouvelle is null || AConfirmer) return true;
        if (!Prete)
        {
            if (installateur.DonneesComptees) return true;
            if (await Telecharger(arret) is not null) return false;
        }
        return !Visible && !occupee() && await Installer() is null;
    }

    /// <summary>La personne ne veut pas attendre.</summary>
    /// <returns>Ce qui l'a empêché, ou null.</returns>
    public async Task<string?> Maintenant()
    {
        if (!installateur.Autorise) { installateur.DemanderLAccord(); return null; }
        return await Telecharger(default) ?? await Installer();
    }

    private async Task<string?> Installer()
    {
        if (Nouvelle is not { } v || !Prete) return "La nouvelle version n'est plus là. Cherche-la à nouveau.";
        _installation = horloge.GetUtcNow();
        Change?.Invoke();
        try
        {
            await Task.Run(() => installateur.Installer(Fichier(v)));
            return null;
        }
        catch (Exception e) when (Panne(e))
        {
            Ratee(null);
            return "L'installation n'a pas pu commencer. Rien n'a changé.";
        }
    }

    /// <summary>L'appareil n'a pas remplacé Lubie.</summary>
    public void Ratee(string? pourquoi)
    {
        _installation = default;
        Change?.Invoke();
        if (pourquoi is not null) Dit?.Invoke(pourquoi);
    }

    /// <summary>L'appareil veut une confirmation, et personne ne regarde : ce sera un bouton, à la prochaine ouverture.</summary>
    public void DemandeConfirmation()
    {
        installateur.AConfirmer = Nouvelle ?? "";
        Ratee(null);
    }

    public void Vouloir(bool oui)
    {
        (installateur.Voulue, installateur.Proposee) = (oui, true);
        Change?.Invoke();
        if (oui) _ = Chercher(false);
    }
}
