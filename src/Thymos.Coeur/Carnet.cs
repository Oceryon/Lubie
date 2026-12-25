using System.Text.Json;

namespace Thymos.Coeur;

public sealed record ResultatImport(int Ajoutees, int MisesAJour, int Inchangees);

public sealed class SauvegardeIllisible(string message) : Exception(message);

/// <summary>
/// Le carnet ouvert : tout est en mémoire, chaque changement est écrit avant d'être visible.
/// Les écrans ne lisent que les données du profil actif.
/// </summary>
public sealed class Carnet(IStockage stockage, TimeProvider horloge)
{
    private const int TitreMaximum = 120;
    private const int NomMaximum = 40;
    private const int NoteMaximum = 2000;
    /// <summary>Deux relevés si proches sont une correction, pas deux humeurs.</summary>
    private static readonly TimeSpan DelaiDeCorrection = TimeSpan.FromMinutes(15);
    /// <summary>Au-delà, l'humeur d'avant ne dit plus rien de l'état au début d'une activité.</summary>
    private static readonly TimeSpan FraicheurDHumeur = TimeSpan.FromHours(3);

    private readonly Dictionary<string, Profil> _profils = [];
    private readonly Dictionary<string, Envie> _envies = [];
    private readonly Dictionary<string, Activite> _activites = [];
    private readonly Dictionary<string, Humeur> _humeurs = [];
    private readonly SemaphoreSlim _ecriture = new(1, 1);
    private Task? _ouverture;

    public event Action? Change;

    public Reglages Reglages { get; private set; } = new();
    /// <summary>Lignes que cette version n'a pas su lire ; elles restent rangées telles quelles.</summary>
    public int LignesIllisibles { get; private set; }

    public DateTimeOffset Maintenant => horloge.GetUtcNow();
    public DateOnly Aujourdhui => JourDe(Maintenant);
    public DateOnly JourDe(DateTimeOffset instant) => DateOnly.FromDateTime(HeureLocale(instant));
    public DateTime HeureLocale(DateTimeOffset instant) => TimeZoneInfo.ConvertTime(instant, horloge.LocalTimeZone).DateTime;

    public IReadOnlyList<Profil> Profils => [.. _profils.Values.Where(p => !p.Supprimee).OrderBy(p => p.CreeLe).ThenBy(p => p.Id, StringComparer.Ordinal)];
    public Profil ProfilActif => _profils[Reglages.ProfilActif];
    public IReadOnlyList<Envie> Envies => [.. Siennes(_envies).OrderByDescending(e => e.CreeLe)];
    public IReadOnlyList<Activite> Activites => [.. Siennes(_activites)];
    public IReadOnlyList<Humeur> Humeurs => [.. Siennes(_humeurs).OrderBy(h => h.Le)];
    public Activite? EnCours => Activites.Where(a => a.Etat == Etat.EnCours).MaxBy(a => a.DebutLe);
    public Humeur? HumeurRecente => Humeurs.LastOrDefault() is { } h && Maintenant - h.Le < FraicheurDHumeur ? h : null;

    public Envie? Envie(string? id) => id is not null && _envies.TryGetValue(id, out var e) && !e.Supprimee ? e : null;

    private IEnumerable<T> Siennes<T>(Dictionary<string, T> fiches) where T : FicheDeProfil =>
        fiches.Values.Where(f => !f.Supprimee && f.ProfilId == Reglages.ProfilActif);

    /// <summary>Lit le carnet, une seule fois même si plusieurs écrans le demandent.</summary>
    public Task Ouvrir()
    {
        lock (_ecriture) return _ouverture ??= Lire();
    }

    private async Task Lire()
    {
        foreach (var ligne in await stockage.LireTout())
        {
            try
            {
                switch (ligne.Genre)
                {
                    case "profil": Garder(_profils, JsonSerializer.Deserialize(ligne.Json, Json.Default.Profil)!); break;
                    case "envie": Garder(_envies, Assainir(JsonSerializer.Deserialize(ligne.Json, Json.Default.Envie)!)); break;
                    case "activite": Garder(_activites, Assainir(JsonSerializer.Deserialize(ligne.Json, Json.Default.Activite)!)); break;
                    case "humeur": Garder(_humeurs, Assainir(JsonSerializer.Deserialize(ligne.Json, Json.Default.Humeur)!)); break;
                    case "reglages": Reglages = JsonSerializer.Deserialize(ligne.Json, Json.Default.Reglages)!; break;
                    default: LignesIllisibles++; break;
                }
            }
            catch (JsonException) { LignesIllisibles++; }
        }

        if (Profils.Count == 0)
        {
            var premier = Dater(new Profil { Nom = "Moi" });
            await Enregistrer([premier]);
        }
        if (!_profils.TryGetValue(Reglages.ProfilActif, out var actif) || actif.Supprimee)
            await Regler(Reglages with { ProfilActif = Profils[0].Id });
    }

    // --- Humeurs

    /// <summary>Note l'humeur du moment, ou corrige celle qui vient d'être notée.</summary>
    public async Task<Humeur> NoterHumeur(int niveau, int? energie = null, string? note = null)
    {
        var derniere = Humeurs.LastOrDefault(h => h.ActiviteId is null);
        var humeur = derniere is not null && Maintenant - derniere.Le < DelaiDeCorrection
            ? derniere with { Niveau = niveau, Energie = energie ?? derniere.Energie, Note = note ?? derniere.Note, ModifieLe = Maintenant }
            : Dater(new Humeur { ProfilId = Reglages.ProfilActif, Le = Maintenant, Niveau = niveau, Energie = energie, Note = note ?? "" });
        humeur = Assainir(humeur);
        await Enregistrer([humeur]);
        return humeur;
    }

    // --- Envies

    public async Task<Envie> Enregistrer(Envie envie)
    {
        envie = Assainir(envie);
        if (envie.Titre.Length == 0) throw new ArgumentException("Une envie a besoin d'un nom.", nameof(envie));
        envie = _envies.ContainsKey(envie.Id)
            ? envie with { ModifieLe = Maintenant }
            : Dater(envie with { ProfilId = Reglages.ProfilActif });
        await Enregistrer([envie]);
        return envie;
    }

    /// <summary>Ajoute des idées toutes faites, sans doubler celles qui sont déjà dans la réserve.</summary>
    public async Task<int> Piocher(IEnumerable<Envie> idees)
    {
        var connues = Envies.Select(e => e.Titre).ToHashSet(StringComparer.CurrentCultureIgnoreCase);
        var nouvelles = idees.Where(i => connues.Add(i.Titre))
            .Select(i => (Fiche)Dater(i with { Id = Guid.NewGuid().ToString("N"), ProfilId = Reglages.ProfilActif })).ToList();
        if (nouvelles.Count > 0) await Enregistrer(nouvelles);
        return nouvelles.Count;
    }

    /// <summary>« Pas aujourd'hui » : l'envie revient demain matin.</summary>
    public Task Reporter(Envie envie)
    {
        var demain = Aujourdhui.AddDays(1).ToDateTime(TimeOnly.MinValue);
        return Enregistrer([envie with
        {
            ReporteeJusquA = new DateTimeOffset(demain, horloge.LocalTimeZone.GetUtcOffset(demain)),
            ModifieLe = Maintenant,
        }]);
    }

    // --- Activités

    public Task<Activite> Commencer(Envie envie) => Ajouter(DepuisEnvie(envie) with
    {
        Etat = Etat.EnCours, DebutLe = Maintenant, HumeurAvant = HumeurRecente?.Niveau,
    });

    public Task<Activite> Planifier(Envie envie, DateOnly jour) => Ajouter(DepuisEnvie(envie) with { Etat = Etat.Prevue, PrevueLe = jour });

    /// <summary>Ajoute une activité qui ne vient pas d'une envie, prévue ou déjà faite.</summary>
    public Task<Activite> AjouterLibre(string titre, Categorie categorie, DateOnly jour, bool faite, int? humeurApres)
    {
        var activite = new Activite { Titre = titre, Categorie = categorie, Etat = faite ? Etat.Faite : Etat.Prevue, PrevueLe = jour };
        if (faite)
        {
            // Un jour passé n'a pas d'heure connue : midi, pour rester dans ce jour quel que soit le fuseau.
            var midi = jour.ToDateTime(new TimeOnly(12, 0));
            var fin = jour == Aujourdhui ? Maintenant : new DateTimeOffset(midi, horloge.LocalTimeZone.GetUtcOffset(midi));
            activite = activite with { FinLe = fin, HumeurApres = humeurApres };
        }
        return Ajouter(activite);
    }

    public Task Demarrer(Activite activite) => Enregistrer([activite with
    {
        Etat = Etat.EnCours, DebutLe = Maintenant, HumeurAvant = HumeurRecente?.Niveau, ModifieLe = Maintenant,
    }]);

    public Task Deplacer(Activite activite, DateOnly jour) => Enregistrer([activite with { PrevueLe = jour, ModifieLe = Maintenant }]);

    /// <summary>Termine une activité et garde le ressenti, qui compte aussi comme un relevé d'humeur.</summary>
    public Task Terminer(Activite activite, int? humeurApres, string note = "")
    {
        var finie = Assainir(activite with
        {
            Etat = Etat.Faite, FinLe = Maintenant, HumeurApres = humeurApres, Note = note, ModifieLe = Maintenant,
        });
        var fiches = new List<Fiche> { finie };
        if (finie.HumeurApres is { } niveau)
            fiches.Add(Dater(new Humeur { ProfilId = finie.ProfilId, Le = Maintenant, Niveau = niveau, ActiviteId = finie.Id }));
        if (Envie(finie.EnvieId) is { Renouvelable: false } envie)
            fiches.Add(envie with { Realisee = true, ModifieLe = Maintenant });
        return Enregistrer(fiches);
    }

    private Activite DepuisEnvie(Envie envie) => new() { EnvieId = envie.Id, Titre = envie.Titre, Categorie = envie.Categorie };

    private async Task<Activite> Ajouter(Activite activite)
    {
        activite = Assainir(Dater(activite with { ProfilId = Reglages.ProfilActif }));
        if (activite.Titre.Length == 0) throw new ArgumentException("Une activité a besoin d'un nom.", nameof(activite));
        await Enregistrer([activite]);
        return activite;
    }

    // --- Suppression et retour en arrière

    /// <summary>
    /// Supprime, et rend de quoi annuler. La fiche reste marquée supprimée pour qu'une fusion ne la ressuscite pas,
    /// mais son texte est effacé tout de suite.
    /// </summary>
    public async Task<Func<Task>> Supprimer(FicheDeProfil fiche)
    {
        var avant = new List<Fiche> { fiche };
        var apres = new List<Fiche> { Effacer(fiche) };
        if (fiche is Activite activite)
        {
            foreach (var humeur in _humeurs.Values.Where(h => !h.Supprimee && h.ActiviteId == activite.Id))
            {
                avant.Add(humeur);
                apres.Add(Effacer(humeur));
            }
            // Une envie d'une seule fois, réalisée par cette activité, retourne dans la réserve.
            if (activite.Etat == Etat.Faite && Envie(activite.EnvieId) is { Realisee: true } envie)
            {
                avant.Add(envie);
                apres.Add(envie with { Realisee = false, ModifieLe = Maintenant });
            }
        }
        await Enregistrer(apres);
        return () => Enregistrer([.. avant.Select(f => f with { ModifieLe = Maintenant })]);
    }

    private Fiche Effacer(Fiche fiche) => fiche switch
    {
        Envie e => e with { Titre = "", Note = "", Supprimee = true, ModifieLe = Maintenant },
        Activite a => a with { Titre = "", Note = "", HumeurAvant = null, HumeurApres = null, Supprimee = true, ModifieLe = Maintenant },
        Humeur h => h with { Note = "", Niveau = 3, Energie = null, Supprimee = true, ModifieLe = Maintenant },
        Profil p => p with { Nom = "", Supprimee = true, ModifieLe = Maintenant },
        _ => throw new ArgumentOutOfRangeException(nameof(fiche)),
    };

    // --- Profils et réglages

    public async Task<Profil> AjouterProfil(string nom)
    {
        var profil = Dater(new Profil { Nom = NomDeProfil(nom) });
        await Enregistrer([profil]);
        return profil;
    }

    public Task Renommer(Profil profil, string nom) => Enregistrer([profil with { Nom = NomDeProfil(nom), ModifieLe = Maintenant }]);

    public Task ChangerDeProfil(Profil profil) => Regler(Reglages with { ProfilActif = profil.Id });

    /// <summary>Supprime un profil et tout ce qui lui appartient. Le dernier ne se supprime pas.</summary>
    public async Task SupprimerProfil(Profil profil)
    {
        var autre = Profils.FirstOrDefault(p => p.Id != profil.Id) ?? throw new InvalidOperationException("Il faut garder au moins un profil.");
        if (Reglages.ProfilActif == profil.Id) await ChangerDeProfil(autre);
        FicheDeProfil[] siennes = [.. _envies.Values, .. _activites.Values, .. _humeurs.Values];
        await Enregistrer([Effacer(profil), .. siennes.Where(f => f.ProfilId == profil.Id && !f.Supprimee).Select(Effacer)]);
    }

    public Task ChangerDeTheme(Theme theme) => Regler(Reglages with { Theme = theme });

    /// <summary>Efface tout, sans trace, et repart d'un carnet neuf.</summary>
    public async Task ToutEffacer()
    {
        var premier = Dater(new Profil { Nom = "Moi" });
        var reglages = new Reglages { ProfilActif = premier.Id, Theme = Reglages.Theme };
        await stockage.Remplacer([Ranger(premier), Ranger(reglages)]);
        _profils.Clear();
        _envies.Clear();
        _activites.Clear();
        _humeurs.Clear();
        LignesIllisibles = 0;
        _profils[premier.Id] = premier;
        Reglages = reglages;
        Change?.Invoke();
    }

    // --- Suggestions et bilan

    public Propositions Proposer(Contexte contexte) => Moteur.Proposer(Envies, Activites, contexte);

    public Bilan FaireLeBilan(int jours) => Bilan.De(Humeurs, Activites, Envies, Maintenant, horloge.LocalTimeZone, jours);

    // --- Sauvegarde

    /// <summary>Tout le carnet, tous profils confondus, suppressions comprises pour qu'une fusion les respecte.</summary>
    public string Exporter() => JsonSerializer.Serialize(new Sauvegarde
    {
        Format = Sauvegarde.FormatAttendu,
        Version = Sauvegarde.VersionConnue,
        ExporteLe = Maintenant,
        Profils = [.. _profils.Values],
        Envies = [.. _envies.Values],
        Activites = [.. _activites.Values],
        Humeurs = [.. _humeurs.Values],
    }, JsonLisible.Default.Sauvegarde);

    /// <summary>Fusionne une sauvegarde : fiche par fiche, la modification la plus récente l'emporte.</summary>
    public async Task<ResultatImport> Importer(string json)
    {
        Sauvegarde? lue;
        try { lue = JsonSerializer.Deserialize(json, JsonLisible.Default.Sauvegarde); }
        catch (JsonException) { throw new SauvegardeIllisible("Ce fichier n'est pas une sauvegarde de Thymos."); }
        if (lue is not { Format: Sauvegarde.FormatAttendu }) throw new SauvegardeIllisible("Ce fichier n'est pas une sauvegarde de Thymos.");
        if (lue.Version > Sauvegarde.VersionConnue) throw new SauvegardeIllisible("Cette sauvegarde vient d'une version plus récente de Thymos. Mets l'appli à jour.");

        var profils = (lue.Profils ?? []).Where(p => p is not null).Select(p => p with { Nom = Couper(p.Nom, NomMaximum) }).ToList();
        var changees = new List<Fiche>();
        int ajoutees = 0, misesAJour = 0, inchangees = 0;

        void Fusionner<T>(Dictionary<string, T> miennes, IEnumerable<T>? recues) where T : Fiche
        {
            foreach (var recue in recues ?? [])
            {
                if (string.IsNullOrEmpty(recue?.Id)) continue;
                if (!miennes.TryGetValue(recue.Id, out var mienne)) { if (!recue.Supprimee) ajoutees++; changees.Add(recue); }
                else if (recue.ModifieLe > mienne.ModifieLe) { misesAJour++; changees.Add(recue); }
                else inchangees++;
            }
        }

        // Sur un appareil neuf, le profil vide créé d'office cède la place à ceux de la sauvegarde.
        var profilVierge = Profils is [var seul] && _envies.Count + _activites.Count + _humeurs.Count == 0
            && profils.Any(p => !p.Supprimee) && profils.All(p => p.Id != seul.Id) ? seul : null;

        Fusionner(_profils, profils);
        Fusionner(_envies, lue.Envies?.Where(e => e is not null).Select(Assainir));
        Fusionner(_activites, lue.Activites?.Where(a => a is not null).Select(Assainir));
        Fusionner(_humeurs, lue.Humeurs?.Where(h => h is not null).Select(Assainir));
        if (profilVierge is not null) changees.Add(Effacer(profilVierge));
        if (changees.Count > 0) await Enregistrer(changees);

        if (Profils.Count == 0) await Enregistrer([Dater(new Profil { Nom = "Moi" })]);
        if (!_profils.TryGetValue(Reglages.ProfilActif, out var actif) || actif.Supprimee) await ChangerDeProfil(Profils[0]);
        return new ResultatImport(ajoutees, misesAJour, inchangees);
    }

    // --- Rangement

    private T Dater<T>(T fiche) where T : Fiche => fiche with { CreeLe = Maintenant, ModifieLe = Maintenant };

    private static void Garder<T>(Dictionary<string, T> fiches, T fiche) where T : Fiche => fiches[fiche.Id] = fiche;

    private async Task Enregistrer(IReadOnlyList<Fiche> fiches)
    {
        await _ecriture.WaitAsync();
        try
        {
            await stockage.Ecrire([.. fiches.Select(Ranger)]);
            foreach (var fiche in fiches)
            {
                switch (fiche)
                {
                    case Profil p: Garder(_profils, p); break;
                    case Envie e: Garder(_envies, e); break;
                    case Activite a: Garder(_activites, a); break;
                    case Humeur h: Garder(_humeurs, h); break;
                }
            }
        }
        finally { _ecriture.Release(); }
        Change?.Invoke();
    }

    private async Task Regler(Reglages reglages)
    {
        await stockage.Ecrire([Ranger(reglages)]);
        Reglages = reglages;
        Change?.Invoke();
    }

    private static Ligne Ranger(Reglages r) => new("reglages", "local", JsonSerializer.Serialize(r, Json.Default.Reglages));

    private static Ligne Ranger(Fiche fiche) => fiche switch
    {
        Profil p => new("profil", p.Id, JsonSerializer.Serialize(p, Json.Default.Profil)),
        Envie e => new("envie", e.Id, JsonSerializer.Serialize(e, Json.Default.Envie)),
        Activite a => new("activite", a.Id, JsonSerializer.Serialize(a, Json.Default.Activite)),
        Humeur h => new("humeur", h.Id, JsonSerializer.Serialize(h, Json.Default.Humeur)),
        _ => throw new ArgumentOutOfRangeException(nameof(fiche)),
    };

    // --- Des valeurs toujours dans les clous, d'où qu'elles viennent

    private static string Couper(string? texte, int maximum)
    {
        texte = (texte ?? "").Trim();
        return texte.Length <= maximum ? texte : texte[..maximum];
    }

    private static string NomDeProfil(string nom) => Couper(nom, NomMaximum) is { Length: > 0 } n ? n : throw new ArgumentException("Un profil a besoin d'un nom.", nameof(nom));

    private static int? Borner(int? valeur, int maximum) => valeur is { } v ? Math.Clamp(v, 1, maximum) : null;

    private static Envie Assainir(Envie e) => e with
    {
        Titre = Couper(e.Titre, TitreMaximum), Note = Couper(e.Note, NoteMaximum),
        Minutes = Math.Clamp(e.Minutes, 5, 1440), Effort = Math.Clamp(e.Effort, 1, 3), Ardeur = Math.Clamp(e.Ardeur, 1, 3),
    };

    private static Activite Assainir(Activite a) => a with
    {
        Titre = Couper(a.Titre, TitreMaximum), Note = Couper(a.Note, NoteMaximum),
        HumeurAvant = Borner(a.HumeurAvant, 5), HumeurApres = Borner(a.HumeurApres, 5),
    };

    private static Humeur Assainir(Humeur h) => h with
    {
        Niveau = Math.Clamp(h.Niveau, 1, 5), Energie = Borner(h.Energie, 3), Note = Couper(h.Note, NoteMaximum),
    };
}
