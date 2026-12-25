namespace Lubie.Coeur;

/// <summary>Un moment du journal : une humeur notée, ou une activité faite avec son ressenti.</summary>
public sealed record Entree(DateTimeOffset Le, Humeur? Humeur, Activite? Activite);

public sealed record JourDeJournal(DateOnly Jour, IReadOnlyList<Entree> Entrees);

public static class Journal
{
    /// <summary>Du plus récent au plus ancien. L'humeur relevée à la fin d'une activité se lit avec elle, pas à part.</summary>
    public static IReadOnlyList<JourDeJournal> De(IEnumerable<Humeur> humeurs, IEnumerable<Activite> activites, Func<DateTimeOffset, DateOnly> jourDe)
    {
        var faites = activites.Where(a => a.Etat == Etat.Faite).ToDictionary(a => a.Id);
        return [.. humeurs.Where(h => h.ActiviteId is null || !faites.ContainsKey(h.ActiviteId)).Select(h => new Entree(h.Le, h, null))
            .Concat(faites.Values.Select(a => new Entree(a.FinLe ?? a.CreeLe, null, a)))
            .OrderByDescending(e => e.Le)
            .GroupBy(e => jourDe(e.Le))
            .Select(g => new JourDeJournal(g.Key, [.. g]))];
    }

    /// <summary>Les seuls moments dont le nom, les mots ou les causes contiennent ce qu'on cherche.</summary>
    public static IReadOnlyList<JourDeJournal> Chercher(IReadOnlyList<JourDeJournal> jours, string recherche) =>
        [.. jours.Select(j => j with { Entrees = [.. j.Entrees.Where(e => Textes.Contient($"{e.Activite?.Titre} {e.Activite?.Note}{e.Humeur?.Note} {Coeur.Mots.Noms(e.Humeur?.Causes ?? Causes.Aucune)}", recherche))] })
            .Where(j => j.Entrees.Count > 0)];

    /// <summary>L'humeur moyenne d'un jour du journal ; vide s'il n'en porte aucune.</summary>
    public static double? Moyenne(JourDeJournal jour)
    {
        var niveaux = jour.Entrees.Select(e => e.Humeur?.Niveau ?? e.Activite?.HumeurApres).OfType<int>().ToList();
        return niveaux.Count == 0 ? null : niveaux.Average();
    }

    /// <summary>
    /// Un bon moment à se rappeler, le même toute la journée : une activité qui a fait remonter l'humeur, ou une belle humeur
    /// racontée. Vide tant qu'il n'y en a pas assez pour que ce ne soit pas toujours le même.
    /// </summary>
    /// <param name="rang">Zéro pour le premier du jour, un pour le suivant.</param>
    public static Entree? BonMoment(IReadOnlyList<JourDeJournal> jours, DateTimeOffset maintenant, int rang = 0)
    {
        const int minimum = 3;
        var bons = jours.SelectMany(j => j.Entrees).Where(e => (maintenant - e.Le).TotalDays >= 2 && EstBon(e)).ToList();
        return bons.Count < minimum ? null : bons
            .OrderByDescending(e => Moteur.Hasard((e.Humeur?.Id ?? e.Activite?.Id)!, maintenant) + (Mots(e).Length > 0 ? 1 : 0))
            .ElementAt(rang % bons.Count);
    }

    /// <summary>Ce que la personne avait écrit sur ce moment.</summary>
    public static string Mots(Entree entree) => entree.Humeur?.Note ?? entree.Activite?.Note ?? "";

    private static bool EstBon(Entree e) =>
        e.Humeur is { Niveau: >= 4, Note.Length: > 0 }
        || e.Activite is { HumeurApres: >= 4 } a && (a.Note.Length > 0 || a.HumeurAvant < a.HumeurApres);
}
