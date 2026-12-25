namespace Lubie.Coeur;

/// <summary>Ce qu'on sait d'une envie par les fois où elle a été faite.</summary>
public sealed record Passe(int Fois, DateTimeOffset? Derniere, Effet Effet, int? Minutes)
{
    private static readonly TimeSpan TropCourt = TimeSpan.FromMinutes(5), TropLong = TimeSpan.FromHours(12);

    public static Passe De(IEnumerable<Activite> activites)
    {
        var faites = activites.Where(a => a.Etat == Etat.Faite && !a.Supprimee).ToList();
        // Démarrée puis terminée aussitôt, ou oubliée toute la nuit : la durée ne veut rien dire.
        var durees = faites.Where(a => !a.FinEstimee).Select(a => a.FinLe - a.DebutLe)
            .Where(d => d >= TropCourt && d <= TropLong).Select(d => d!.Value.TotalMinutes).Order().ToList();
        return new Passe(faites.Count, faites.Max(a => a.FinLe), Effet.De(faites),
            durees.Count >= Effet.FoisMinimum ? (int)Math.Round(durees[durees.Count / 2] / 5) * 5 : null);
    }

    /// <summary>La durée à compter d'après l'habitude, parmi celles proposées ; vide si on n'en sait rien.</summary>
    public int? DureeAPrevoir => Minutes is not { } m ? null : Envie.Durees.Cast<int?>().FirstOrDefault(d => d * 1.15 >= m) ?? Envie.Durees[^1];
}
