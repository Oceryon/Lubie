namespace Thymos.Coeur;

/// <summary>L'humeur moyenne d'un jour ; vide quand rien n'a été relevé.</summary>
public sealed record JourDHumeur(DateOnly Jour, double? Moyenne, int Releves);

public sealed record EffetNomme(string Nom, Effet Effet);

public sealed record EnvieEndormie(Envie Envie, int Jours);

public sealed record Bilan(
    IReadOnlyList<JourDHumeur> Jours,
    double? HumeurMoyenne,
    int ActivitesFaites,
    IReadOnlyList<EffetNomme> ParActivite,
    IReadOnlyList<EffetNomme> ParCategorie,
    int RelevesAvantApres,
    IReadOnlyList<EnvieEndormie> Endormies,
    bool PeriodeDifficile)
{
    public const int JoursDeSommeil = 21;

    public static Bilan De(IReadOnlyList<Humeur> humeurs, IReadOnlyList<Activite> activites, IReadOnlyList<Envie> envies,
        DateTimeOffset maintenant, TimeZoneInfo fuseau, int nombreDeJours)
    {
        DateOnly JourDe(DateTimeOffset instant) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, fuseau).DateTime);

        var aujourdhui = JourDe(maintenant);
        var debut = aujourdhui.AddDays(1 - nombreDeJours);
        var parJour = humeurs.Where(h => !h.Supprimee).ToLookup(h => JourDe(h.Le));
        JourDHumeur Resumer(DateOnly jour)
        {
            var niveaux = parJour[jour].Select(h => h.Niveau).ToList();
            return new JourDHumeur(jour, niveaux.Count == 0 ? null : niveaux.Average(), niveaux.Count);
        }

        var jours = Enumerable.Range(0, nombreDeJours).Select(i => Resumer(debut.AddDays(i))).ToList();
        // La moyenne se fait par jour : dix relevés un mauvais jour ne pèsent pas dix jours.
        var releves = jours.Where(j => j.Moyenne is not null).Select(j => j.Moyenne!.Value).ToList();

        var faites = activites.Where(a => !a.Supprimee && a.Etat == Etat.Faite).ToList();
        // Le même titre saisi deux fois compte pour une seule activité.
        var parActivite = faites
            .GroupBy(a => a.Titre.Trim().ToLower(Mots.Francais))
            .Select(g => new EffetNomme(g.Last().Titre, Effet.De(g)))
            .Where(e => e.Effet.Parlant)
            .OrderByDescending(e => e.Effet.Prudent)
            .ToList();
        var parCategorie = faites
            .GroupBy(a => a.Categorie)
            // Un genre réduit à une seule activité ne dirait rien de plus qu'elle.
            .Where(g => g.Select(a => a.Titre.Trim().ToLower(Mots.Francais)).Distinct().Count() > 1)
            .Select(g => new EffetNomme(Mots.Nom(g.Key), Effet.De(g)))
            .Where(e => e.Effet.Parlant)
            .OrderByDescending(e => e.Effet.Prudent)
            .ToList();

        var occupees = activites.Where(a => !a.Supprimee && a.EnvieId is not null).ToLookup(a => a.EnvieId!);
        var endormies = envies
            .Where(e => !e.Supprimee && !e.Realisee && !occupees[e.Id].Any(a => a.Etat != Etat.Faite))
            .Select(e => new EnvieEndormie(e, (int)(maintenant - occupees[e.Id].Select(a => a.FinLe ?? e.CreeLe).Append(e.CreeLe).Max()).TotalDays))
            .Where(e => e.Jours >= JoursDeSommeil)
            .OrderByDescending(e => e.Jours)
            .ToList();

        var quinzaine = Enumerable.Range(0, 14).Select(i => Resumer(aujourdhui.AddDays(-i))).Where(j => j.Moyenne is not null).ToList();

        return new Bilan(
            jours,
            releves.Count == 0 ? null : releves.Average(),
            faites.Count(a => a.FinLe is { } fin && JourDe(fin) >= debut),
            parActivite,
            parCategorie,
            Effet.De(faites).Fois,
            endormies,
            quinzaine.Count >= 5 && quinzaine.Average(j => j.Moyenne!.Value) <= 1.8);
    }
}
