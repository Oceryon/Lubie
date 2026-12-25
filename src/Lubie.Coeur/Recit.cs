namespace Lubie.Coeur;

/// <summary>La période en quelques phrases, pour qui ne lit pas les courbes. Rien n'y est jugé ni promis.</summary>
public static class Recit
{
    /// <summary>En dessous, comparer deux périodes ou nommer un plus beau jour ne veut rien dire.</summary>
    private const int JoursMinimum = 5;
    /// <summary>En dessous, deux moyennes se ressemblent.</summary>
    private const double EcartParlant = 0.3;

    /// <param name="jours">Les jours de la période, du plus ancien à aujourd'hui.</param>
    /// <param name="avant">Autant de jours, juste avant.</param>
    public static IReadOnlyList<string> De(IReadOnlyList<JourDHumeur> jours, IReadOnlyList<JourDHumeur> avant, IReadOnlyList<Activite> faites, Func<DateTimeOffset, DateOnly> jourDe)
    {
        var phrases = new List<string>();
        var notes = jours.Where(j => j.Moyenne is not null).ToList();
        var notesAvant = avant.Where(j => j.Moyenne is not null).ToList();
        if (notes.Count >= JoursMinimum && notesAvant.Count >= JoursMinimum)
        {
            double maintenant = notes.Average(j => j.Moyenne!.Value), autrefois = notesAvant.Average(j => j.Moyenne!.Value);
            phrases.Add(Math.Abs(maintenant - autrefois) < EcartParlant
                ? $"Ton humeur ressemble à celle des {jours.Count} jours d'avant."
                : $"Ton humeur est plus {(maintenant > autrefois ? "haute" : "basse")} que les {jours.Count} jours d'avant : {Chiffre(maintenant)} contre {Chiffre(autrefois)}.");
        }

        var debut = jours[0].Jour;
        var recentes = faites.Where(a => jourDe(a.FinLe ?? a.CreeLe) >= debut).ToList();
        if (notes.Count >= JoursMinimum && notes.OrderByDescending(j => j.Moyenne).ThenByDescending(j => j.Releves).ThenByDescending(j => j.Jour).First() is { Moyenne: >= 4 } beau)
        {
            var ceJour = recentes.Where(a => jourDe(a.FinLe ?? a.CreeLe) == beau.Jour).Select(a => a.Titre).Distinct().Take(2).ToList();
            phrases.Add($"Ton plus beau jour : {Mots.Date(beau.Jour, jours[^1].Jour)}{(ceJour.Count == 0 ? "" : $", avec {Liste(ceJour)}")}.");
        }

        string Cle(Activite a) => a.EnvieId ?? a.Titre.Trim().ToLower(Mots.Francais);
        var souvent = recentes.GroupBy(Cle).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).FirstOrDefault();
        if (souvent?.Count() >= 2) phrases.Add($"Ce que tu as fait le plus souvent : {Entre(souvent.Last().Titre)}, {souvent.Count()} fois.");

        var anciennes = faites.Where(a => jourDe(a.FinLe ?? a.CreeLe) < debut).Select(Cle).ToHashSet();
        // Au tout début du carnet, tout est une première fois : ça ne dirait rien.
        var premieres = anciennes.Count == 0 ? [] : recentes.Where(a => !anciennes.Contains(Cle(a))).GroupBy(Cle).Select(g => g.Last().Titre).ToList();
        if (premieres.Count > 0)
            phrases.Add($"Pour la première fois : {Liste([.. premieres.Take(3)])}{(premieres.Count > 3 ? $", et {Mots.Compte(premieres.Count - 3, "autre", "autres")}" : "")}.");
        return phrases;
    }

    private static string Chiffre(double moyenne) => moyenne.ToString("0.0", Mots.Francais);

    /// <summary>Les titres sont de la main de la personne : les guillemets évitent d'avoir à les accorder à la phrase.</summary>
    private static string Entre(string titre) => $"« {titre} »";

    private static string Liste(IReadOnlyList<string> titres) => titres.Count == 1
        ? Entre(titres[0])
        : $"{string.Join(", ", titres.Take(titres.Count - 1).Select(Entre))} et {Entre(titres[^1])}";
}
