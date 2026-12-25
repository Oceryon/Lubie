namespace Lubie.Coeur;

/// <summary>Ce qui joue sur une humeur, dans un sens ou dans l'autre. Plusieurs à la fois ; les valeurs ne changent jamais, elles sont rangées dans les carnets.</summary>
[Flags]
public enum Causes { Aucune = 0, Sommeil = 1, Travail = 2, Famille = 4, Amis = 8, Sante = 16, Argent = 32, Meteo = 64, Actualite = 128 }

/// <summary>L'humeur moyenne des moments où une cause est notée, comparée à celle des autres.</summary>
public sealed record PoidsDUneCause(Causes Cause, int Fois, double Avec, double Sans)
{
    /// <summary>En dessous, d'un côté comme de l'autre, on ne compare pas.</summary>
    public const int FoisMinimum = 3;

    public double Ecart => Avec - Sans;

    /// <summary>De la cause la plus lourde à la plus légère. Seuls comptent les moments où au moins une cause est notée : les autres ne disent rien.</summary>
    public static IReadOnlyList<PoidsDUneCause> De(IEnumerable<Humeur> humeurs)
    {
        var parlantes = humeurs.Where(h => !h.Supprimee && h.Causes != Causes.Aucune).ToList();
        var poids = new List<PoidsDUneCause>();
        foreach (var cause in Mots.ToutesLesCauses)
        {
            var parts = parlantes.ToLookup(h => h.Causes.HasFlag(cause), h => h.Niveau);
            if (parts[true].Count() >= FoisMinimum && parts[false].Count() >= FoisMinimum)
                poids.Add(new PoidsDUneCause(cause, parts[true].Count(), parts[true].Average(), parts[false].Average()));
        }
        return [.. poids.OrderBy(p => p.Ecart)];
    }
}
