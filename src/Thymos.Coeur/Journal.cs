namespace Thymos.Coeur;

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
}
