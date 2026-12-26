using System.Text.Json;

namespace Lubie.Coeur;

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
    private static readonly TimeSpan DelaiDeSauvegarde = TimeSpan.FromDays(30);
    /// <summary>Au-delà de la durée prévue plus ce délai, l'activité est sans doute finie depuis un moment.</summary>
    private static readonly TimeSpan DelaiDOubli = TimeSpan.FromHours(2);
    /// <summary>En dessous, il n'y a pas encore de quoi déranger quelqu'un pour une sauvegarde.</summary>
    private const int FichesAPerdre = 20;

    private readonly Dictionary<string, Profil> _profils = [];
    private readonly Dictionary<string, Envie> _envies = [];
    private readonly Dictionary<string, Activite> _activites = [];
    private readonly Dictionary<string, Humeur> _humeurs = [];
    private readonly SemaphoreSlim _ecriture = new(1, 1);
    private Task? _ouverture;
    /// <summary>
    /// Ce que les écrans relisent sans cesse, préparé une fois par changement : avec trois ans de carnet, trier à chaque
    /// lecture se sentait sous le doigt. Remplacé d'un bloc, jamais vidé, pour qu'une lecture en cours garde un ensemble cohérent.
    /// </summary>
    private Vues _vues = new();

    private sealed class Vues
    {
        public IReadOnlyList<Envie>? Envies;
        public IReadOnlyList<Activite>? Activites;
        public IReadOnlyList<Humeur>? Humeurs;
        public IReadOnlyList<JourDeJournal>? Journal;
    }

    private void Prevenir()
    {
        _vues = new Vues();
        Change?.Invoke();
    }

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
    public IReadOnlyList<Envie> Envies => _vues.Envies ??= [.. Siennes(_envies).OrderByDescending(e => e.CreeLe)];
    public IReadOnlyList<Activite> Activites => _vues.Activites ??= [.. Siennes(_activites)];
    public IReadOnlyList<Humeur> Humeurs => _vues.Humeurs ??= [.. Siennes(_humeurs).OrderBy(h => h.Le)];
    public IReadOnlyList<Activite> EnCours => [.. Activites.Where(a => a.Etat == Etat.EnCours).OrderByDescending(a => a.DebutLe)];
    public IReadOnlyList<JourDeJournal> Journal => _vues.Journal ??= Coeur.Journal.De(Humeurs, Activites, JourDe);
    public Humeur? HumeurRecente => Humeurs.LastOrDefault() is { } h && Maintenant - h.Le < FraicheurDHumeur ? h : null;

    public Envie? Envie(string? id) => id is not null && _envies.TryGetValue(id, out var e) && !e.Supprimee ? e : null;

    /// <summary>Une envie du même nom, aux accents et aux majuscules près.</summary>
    public Envie? Semblable(string titre) => Envies.Where(e => Textes.Pareils(e.Titre, titre)).OrderBy(e => e.Realisee).FirstOrDefault();

    /// <summary>Vrai quand la date limite de l'envie est derrière nous.</summary>
    public bool EstPassee(Envie envie) => envie.JusquAu < Aujourdhui;

    public Passe PasseDe(Envie envie) => Passe.De(Activites.Where(a => a.EnvieId == envie.Id));

    private IEnumerable<T> Siennes<T>(Dictionary<string, T> fiches) where T : FicheDeProfil =>
        fiches.Values.Where(f => !f.Supprimee && f.ProfilId == Reglages.ProfilActif);

    /// <summary>Lit le carnet, une seule fois même si plusieurs écrans le demandent.</summary>
    public Task Ouvrir()
    {
        lock (_ecriture) return _ouverture ??= Lire();
    }

    private async Task Lire()
    {
        if (!LireLeBloc(await stockage.LireEnBloc())) await LireLigneParLigne();

        if (Profils.Count == 0)
        {
            var premier = Dater(new Profil { Nom = "Moi" });
            await Enregistrer([premier]);
            // Un carnet neuf n'a pas connu la version d'avant : rien n'y est nouveau.
            Reglages = Reglages with { VersionVue = Nouveautes.Version };
        }
        if (!_profils.TryGetValue(Reglages.ProfilActif, out var actif) || actif.Supprimee)
            await Regler(Reglages with { ProfilActif = Profils[0].Id });
    }

    /// <summary>Faux si une seule fiche ne se lit pas : ligne par ligne, on ne perdra qu'elle.</summary>
    private bool LireLeBloc(byte[]? json)
    {
        if (json is null) return false;
        Bloc bloc;
        try { bloc = JsonSerializer.Deserialize(json, Json.Default.Bloc)!; }
        catch (JsonException) { return false; }
        foreach (var p in bloc.Profil) Garder(_profils, p);
        foreach (var e in bloc.Envie) Garder(_envies, Assainir(e));
        foreach (var a in bloc.Activite) Garder(_activites, Assainir(a));
        foreach (var h in bloc.Humeur) Garder(_humeurs, Assainir(h));
        Reglages = bloc.Reglages.LastOrDefault() ?? Reglages;
        LignesIllisibles = bloc.Inconnues;
        return true;
    }

    private async Task LireLigneParLigne()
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
    }

    /// <summary>Redessine les écrans : au retour dans l'appli, l'heure et le jour ont changé, pas les données.</summary>
    public void Rafraichir() => Prevenir();

    // --- Humeurs

    /// <summary>Note l'humeur du moment, ou corrige celle qui vient d'être notée.</summary>
    public async Task<Humeur> NoterHumeur(int niveau, int? energie = null, string? note = null, Causes? causes = null)
    {
        var derniere = Humeurs.LastOrDefault(h => h.ActiviteId is null);
        var humeur = derniere is not null && Maintenant - derniere.Le < DelaiDeCorrection
            ? derniere with { Niveau = niveau, Energie = energie ?? derniere.Energie, Note = note ?? derniere.Note, Causes = causes ?? derniere.Causes, ModifieLe = Maintenant }
            : Dater(new Humeur { ProfilId = Reglages.ProfilActif, Le = Maintenant, Niveau = niveau, Energie = energie, Note = note ?? "", Causes = causes ?? Causes.Aucune });
        humeur = Assainir(humeur);
        await Enregistrer([humeur]);
        return humeur;
    }

    /// <summary>Note l'humeur du moment et rend de quoi s'en dédire : l'humeur qu'elle corrigeait revient, sinon rien ne reste.</summary>
    public async Task<Func<Task>> NoterDUnAppui(int niveau)
    {
        var avant = Humeurs.LastOrDefault(h => h.ActiviteId is null);
        var humeur = await NoterHumeur(niveau);
        return () => Enregistrer([avant?.Id == humeur.Id ? avant with { ModifieLe = Maintenant } : Effacer(humeur)]);
    }

    /// <summary>Corrige une humeur du journal, ou en ajoute une à un moment passé.</summary>
    public Task RangerHumeur(Humeur humeur, DateOnly jour, TimeOnly heure)
    {
        // Le formulaire ne connaît que les minutes : un moment inchangé garde ses secondes.
        var avant = HeureLocale(humeur.Le);
        var le = DateOnly.FromDateTime(avant) == jour && (avant.Hour, avant.Minute) == (heure.Hour, heure.Minute) ? humeur.Le : InstantPasse(jour, heure);
        humeur = Assainir(humeur with { Le = le });
        return Enregistrer([_humeurs.ContainsKey(humeur.Id) ? humeur with { ModifieLe = Maintenant } : Dater(humeur with { ProfilId = Reglages.ProfilActif })]);
    }

    /// <summary>Cette heure-là, ce jour-là, sans jamais dépasser le présent.</summary>
    private DateTimeOffset InstantPasse(DateOnly jour, TimeOnly heure)
    {
        var local = jour.ToDateTime(heure);
        var instant = new DateTimeOffset(local, horloge.LocalTimeZone.GetUtcOffset(local));
        return instant > Maintenant ? Maintenant : instant;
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
    public async Task<IReadOnlyList<Envie>> Piocher(IEnumerable<Envie> idees)
    {
        // Deux liens du même site portent le même nom : c'est leur note qui les distingue.
        var connues = Envies.ToList();
        bool Connue(Envie idee) => connues.Exists(c => Textes.Pareils(c.Titre, idee.Titre) && (idee.Note.Length == 0 || idee.Note == c.Note));
        var nouvelles = new List<Envie>();
        foreach (var idee in idees.Select(Assainir).Where(i => i.Titre.Length > 0))
        {
            if (Connue(idee)) continue;
            connues.Add(idee);
            nouvelles.Add(Dater(idee with { Id = Guid.NewGuid().ToString("N"), ProfilId = Reglages.ProfilActif }));
        }
        if (nouvelles.Count > 0) await Enregistrer(nouvelles);
        return nouvelles;
    }

    /// <summary>Retire d'un coup des envies qui viennent d'être ajoutées.</summary>
    public Task Retirer(IEnumerable<Envie> envies) => Enregistrer([.. envies.Select(Effacer)]);

    /// <summary>« Pas aujourd'hui » : l'envie revient demain matin.</summary>
    public Task Reporter(Envie envie)
    {
        var demain = Aujourdhui.AddDays(1).ToDateTime(TimeOnly.MinValue);
        return Enregistrer([envie with
        {
            ReporteeJusquA = new DateTimeOffset(demain, horloge.LocalTimeZone.GetUtcOffset(demain)),
            Reports = envie.Reports + 1,
            ModifieLe = Maintenant,
        }]);
    }

    /// <summary>
    /// Une activité faite hors de la réserve y entre, avec son passé : toutes celles du même nom lui sont rattachées.
    /// Rend de quoi annuler.
    /// </summary>
    public async Task<Func<Task>> EnFaireUneEnvie(Activite activite)
    {
        var siennes = Activites.Where(a => Envie(a.EnvieId) is null && Textes.Pareils(a.Titre, activite.Titre)).ToList();
        var connue = Semblable(activite.Titre);
        var envie = connue is not null
            ? connue with { Realisee = false, ModifieLe = Maintenant }
            : Dater(new Envie
            {
                ProfilId = Reglages.ProfilActif, Titre = activite.Titre, Categorie = activite.Categorie,
                Minutes = Passe.De(siennes).DureeAPrevoir ?? new Envie().Minutes,
            });
        await Enregistrer([envie, .. siennes.Select(a => a with { EnvieId = envie.Id, ModifieLe = Maintenant })]);
        return () => Enregistrer([connue is null ? Effacer(envie) : connue with { ModifieLe = Maintenant }, .. siennes.Select(a => a with { ModifieLe = Maintenant })]);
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
            activite = activite with { FinLe = jour == Aujourdhui ? Maintenant : InstantPasse(jour, Midi), HumeurApres = humeurApres };
        }
        return Ajouter(activite);
    }

    private static readonly TimeOnly Midi = new(12, 0);

    /// <summary>Faux pour une activité ajoutée à un jour passé : midi n'y est qu'une convention.</summary>
    public bool HeureConnue(Activite activite) => activite.DebutLe is not null || activite.FinLe is { } fin && HeureLocale(fin).TimeOfDay != Midi.ToTimeSpan();

    /// <summary>Commence une activité prévue, et rend de quoi annuler.</summary>
    public async Task<Func<Task>> Demarrer(Activite activite)
    {
        await Enregistrer([activite with
        {
            Etat = Etat.EnCours, DebutLe = Maintenant, HumeurAvant = HumeurRecente?.Niveau, ModifieLe = Maintenant,
        }]);
        return () => Enregistrer([activite with { ModifieLe = Maintenant }]);
    }

    /// <summary>Corrige une activité prévue : son nom, son genre, son jour, un mot pour s'en souvenir.</summary>
    public Task Modifier(Activite activite)
    {
        activite = Assainir(activite with { ModifieLe = Maintenant });
        if (activite.Titre.Length == 0) throw new ArgumentException("Une activité a besoin d'un nom.", nameof(activite));
        return Enregistrer([activite]);
    }

    public Task Deplacer(Activite activite, DateOnly jour) => Enregistrer([activite with { PrevueLe = jour, ModifieLe = Maintenant }]);

    /// <summary>
    /// Quand une activité s'est sans doute terminée, si ce n'est pas maintenant : prévue un jour passé, ou commencée depuis
    /// bien plus longtemps qu'elle ne dure. Sans cela, une marche d'hier se noterait à ce matin.
    /// </summary>
    public DateTimeOffset? FinProbable(Activite activite)
    {
        if (activite.Etat == Etat.Prevue) return activite.PrevueLe < Aujourdhui ? InstantPasse(activite.PrevueLe.Value, Midi) : null;
        if (activite.DebutLe is not { } debut) return null;
        var fin = debut.AddMinutes(Envie(activite.EnvieId)?.Minutes ?? new Envie().Minutes);
        return Maintenant - fin > DelaiDOubli ? fin : null;
    }

    /// <summary>
    /// Termine une activité et garde le ressenti, qui compte aussi comme un relevé d'humeur. Rend de quoi annuler.
    /// Une fin passée est une supposition, et se note comme telle.
    /// </summary>
    public async Task<Func<Task>> Terminer(Activite activite, int? humeurApres, string note = "", DateTimeOffset? fin = null)
    {
        var finie = Assainir(activite with
        {
            Etat = Etat.Faite, FinLe = fin ?? Maintenant, FinEstimee = fin is not null, HumeurApres = humeurApres, Note = note, ModifieLe = Maintenant,
        });
        var ressenti = Ressenti(finie);
        var avant = new List<Fiche> { activite };
        var apres = new List<Fiche> { finie };
        if (Envie(finie.EnvieId) is { } envie && (!envie.Renouvelable || envie.Reports > 0))
        {
            avant.Add(envie);
            apres.Add(envie with { Realisee = !envie.Renouvelable, Reports = 0, ModifieLe = Maintenant });
        }
        await Enregistrer([.. apres, .. ressenti]);
        return () => Enregistrer([.. avant.Select(f => f with { ModifieLe = Maintenant }), .. ressenti.Select(Effacer)]);
    }

    /// <summary>Corrige une activité faite. Changée de jour, elle garde son heure ; l'humeur relevée à la fin la suit.</summary>
    public Task Corriger(Activite activite, DateOnly jour)
    {
        var fin = activite.FinLe ?? activite.CreeLe;
        if (JourDe(fin) != jour)
        {
            var nouvelle = InstantPasse(jour, TimeOnly.FromDateTime(HeureLocale(fin)));
            activite = activite with { FinLe = nouvelle, DebutLe = activite.DebutLe + (nouvelle - fin) };
        }
        activite = Assainir(activite with { ModifieLe = Maintenant });
        if (activite.Titre.Length == 0) throw new ArgumentException("Une activité a besoin d'un nom.", nameof(activite));
        return Enregistrer([activite, .. Ressenti(activite)]);
    }

    /// <summary>L'humeur relevée à la fin d'une activité : créée, mise d'accord avec elle, ou effacée si elle n'en a plus.</summary>
    private List<Fiche> Ressenti(Activite activite)
    {
        var liees = _humeurs.Values.Where(h => !h.Supprimee && h.ActiviteId == activite.Id).ToList();
        if (activite.HumeurApres is not { } niveau) return [.. liees.Select(Effacer)];
        var le = activite.FinLe ?? Maintenant;
        return liees.Count == 0
            ? [Dater(new Humeur { ProfilId = activite.ProfilId, Le = le, Niveau = niveau, ActiviteId = activite.Id })]
            : [.. liees.Select(h => h with { Le = le, Niveau = niveau, ModifieLe = Maintenant })];
    }

    private Activite DepuisEnvie(Envie envie) => new() { EnvieId = envie.Id, Titre = envie.Titre, Categorie = envie.Categorie };

    private async Task<Activite> Ajouter(Activite activite)
    {
        activite = Assainir(Dater(activite with { ProfilId = Reglages.ProfilActif }));
        if (activite.Titre.Length == 0) throw new ArgumentException("Une activité a besoin d'un nom.", nameof(activite));
        await Enregistrer([activite, .. Ressenti(activite)]);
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
        Envie e => e with { Titre = "", Note = "", PremierPas = "", Supprimee = true, ModifieLe = Maintenant },
        Activite a => a with { Titre = "", Note = "", HumeurAvant = null, HumeurApres = null, Supprimee = true, ModifieLe = Maintenant },
        Humeur h => h with { Note = "", Niveau = 3, Energie = null, Causes = Causes.Aucune, Supprimee = true, ModifieLe = Maintenant },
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

    public Task MontrerLesBonsMoments(bool oui) => Regler(Reglages with { BonsMoments = oui });

    /// <summary>Vrai une fois après une mise à jour qui apporte quelque chose à dire. De la 1.5.0 à la 1.5.1, une simple correction, rien ne s'annonce.</summary>
    public bool NouveautesAMontrer => Nouveautes.Serie(Reglages.VersionVue) != Nouveautes.Serie(Nouveautes.Version) && Nouveautes.CetteVersion.Count > 0;

    public Task NouveautesVues() => Regler(Reglages with { VersionVue = Nouveautes.Version });

    public Task ChangerDeTheme(Theme theme) => Regler(Reglages with { Theme = theme });

    /// <summary>Efface tout, sans trace, et repart d'un carnet neuf.</summary>
    public async Task ToutEffacer()
    {
        var premier = Dater(new Profil { Nom = "Moi" });
        var reglages = new Reglages { ProfilActif = premier.Id, Theme = Reglages.Theme, VersionVue = Reglages.VersionVue };
        await stockage.Remplacer([Ranger(premier), Ranger(reglages)]);
        _profils.Clear();
        _envies.Clear();
        _activites.Clear();
        _humeurs.Clear();
        LignesIllisibles = 0;
        _profils[premier.Id] = premier;
        Reglages = reglages;
        Prevenir();
    }

    // --- Suggestions et bilan

    /// <summary>Le jour et le moment de la journée se lisent à l'heure de la personne, pas en temps universel.</summary>
    public Propositions Proposer(Contexte contexte) =>
        Moteur.Proposer(Envies, Activites, contexte with { Maintenant = TimeZoneInfo.ConvertTime(contexte.Maintenant, horloge.LocalTimeZone) });

    /// <summary>De quoi se souvenir quand ça ne va pas, si on le veut.</summary>
    public Entree? BonMoment(int rang = 0) => Reglages.BonsMoments ? Coeur.Journal.BonMoment(Journal, HeureDIci, rang) : null;

    private DateTimeOffset HeureDIci => TimeZoneInfo.ConvertTime(Maintenant, horloge.LocalTimeZone);

    public Bilan FaireLeBilan(int jours) => Bilan.De(Humeurs, Activites, Envies, Maintenant, horloge.LocalTimeZone, jours);

    /// <summary>Le journal en texte, du premier jour demandé à aujourd'hui.</summary>
    public string EcrireLeJournal(DateOnly depuis, bool avecLesNotes) => JournalEnTexte.Ecrire(
        [.. Journal.Where(j => j.Jour >= depuis)],
        Profils.Count > 1 ? ProfilActif.Nom : null,
        avecLesNotes,
        e => e.Activite is { } a && !HeureConnue(a) ? null : HeureLocale(e.Le).ToString("HH:mm"));

    // --- Sauvegarde

    /// <summary>Vrai quand un mois de carnet n'existe que sur cet appareil.</summary>
    public bool SauvegardeConseillee
    {
        get
        {
            if (Maintenant < Reglages.RappelReporteJusquA) return false;
            List<Fiche> fiches = [.. _envies.Values, .. _activites.Values, .. _humeurs.Values];
            fiches.RemoveAll(f => f.Supprimee);
            if (fiches.Count == 0) return false;
            var repere = Reglages.DerniereSauvegardeLe ?? fiches.Min(f => f.CreeLe);
            return Maintenant - repere >= DelaiDeSauvegarde && fiches.Count(f => f.ModifieLe > repere) >= FichesAPerdre;
        }
    }

    public Task NoterLaSauvegarde() => Regler(Reglages with { DerniereSauvegardeLe = Maintenant, RappelReporteJusquA = null });

    public Task ReporterLeRappel() => Regler(Reglages with { RappelReporteJusquA = Maintenant + DelaiDeSauvegarde });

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

    /// <summary>Vrai pour une sauvegarde protégée par un mot de passe, qu'il faut d'abord ouvrir.</summary>
    public static bool EstProtegee(string json)
    {
        try
        {
            using var lue = JsonDocument.Parse(json);
            return lue.RootElement.ValueKind == JsonValueKind.Object
                && lue.RootElement.TryGetProperty("format", out var f) && f.ValueKind == JsonValueKind.String && f.GetString() == Sauvegarde.FormatProtege;
        }
        catch (JsonException) { return false; }
    }

    /// <summary>Fusionne une sauvegarde : fiche par fiche, la modification la plus récente l'emporte.</summary>
    public async Task<ResultatImport> Importer(string json)
    {
        Sauvegarde? lue;
        try { lue = JsonSerializer.Deserialize(json, JsonLisible.Default.Sauvegarde); }
        catch (JsonException) { throw new SauvegardeIllisible("Ce fichier n'est pas une sauvegarde de Lubie."); }
        if (lue is not { Format: Sauvegarde.FormatAttendu }) throw new SauvegardeIllisible("Ce fichier n'est pas une sauvegarde de Lubie.");
        if (lue.Version > Sauvegarde.VersionConnue) throw new SauvegardeIllisible("Cette sauvegarde vient d'une version plus récente de Lubie. Mets l'appli à jour.");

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
        var neuf = _envies.Count + _activites.Count + _humeurs.Count == 0;
        var profilVierge = Profils is [var seul] && neuf
            && profils.Any(p => !p.Supprimee) && profils.All(p => p.Id != seul.Id) ? seul : null;

        Fusionner(_profils, profils);
        Fusionner(_envies, lue.Envies?.Where(e => e is not null).Select(Assainir));
        Fusionner(_activites, lue.Activites?.Where(a => a is not null).Select(Assainir));
        Fusionner(_humeurs, lue.Humeurs?.Where(h => h is not null).Select(Assainir));
        if (profilVierge is not null) changees.Add(Effacer(profilVierge));
        if (changees.Count > 0) await Enregistrer(changees);

        if (Profils.Count == 0) await Enregistrer([Dater(new Profil { Nom = "Moi" })]);
        if (!_profils.TryGetValue(Reglages.ProfilActif, out var actif) || actif.Supprimee) await ChangerDeProfil(Profils[0]);
        // Rempli par ce fichier, l'appareil n'a rien de plus que lui.
        if (neuf && lue.ExporteLe != default && lue.ExporteLe <= Maintenant) await Regler(Reglages with { DerniereSauvegardeLe = lue.ExporteLe });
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
        Prevenir();
    }

    private async Task Regler(Reglages reglages)
    {
        await stockage.Ecrire([Ranger(reglages)]);
        Reglages = reglages;
        Prevenir();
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
        Titre = Couper(e.Titre, TitreMaximum), Note = Couper(e.Note, NoteMaximum), PremierPas = Couper(e.PremierPas, TitreMaximum),
        Minutes = Math.Clamp(e.Minutes, 5, 1440), Effort = Math.Clamp(e.Effort, 1, 3), Ardeur = Math.Clamp(e.Ardeur, 1, 3), Reports = Math.Max(0, e.Reports),
        Rythme = e.Rythme is { } r ? Math.Clamp(r, 1, 365) : null,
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
