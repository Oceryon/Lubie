namespace Thymos.Coeur;

/// <summary>Ce qu'une activité a fait à l'humeur, d'après les fois où elle a été relevée avant et après.</summary>
public sealed record Effet(int Fois, int Hausses, int Baisses, double Moyenne)
{
    /// <summary>En dessous, on ne tire aucune conclusion.</summary>
    public const int FoisMinimum = 3;

    public static readonly Effet Aucun = new(0, 0, 0, 0);

    public bool Parlant => Fois >= FoisMinimum;

    /// <summary>La moyenne ramenée vers zéro tant que les relevés sont rares : une seule bonne fois ne prouve rien.</summary>
    public double Prudent => Fois == 0 ? 0 : Moyenne * Fois / (Fois + 2.0);

    public static Effet De(IEnumerable<Activite> activites)
    {
        int fois = 0, hausses = 0, baisses = 0, somme = 0;
        foreach (var a in activites)
        {
            if (a.Etat != Etat.Faite || a.HumeurAvant is not { } avant || a.HumeurApres is not { } apres) continue;
            fois++;
            somme += apres - avant;
            if (apres > avant) hausses++;
            else if (apres < avant) baisses++;
        }
        return fois == 0 ? Aucun : new Effet(fois, hausses, baisses, (double)somme / fois);
    }
}
