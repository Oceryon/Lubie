using Thymos.Coeur;

namespace Thymos.Ecrans.Composants;

internal static class Listes
{
    public static readonly (int, string)[] Temps = [.. new[] { 15, 30, 60, 120, 240, 480 }.Select(m => (m, Mots.Duree(m)))];
    public static readonly (int?, string)[] Energies = [.. Enumerable.Range(1, 3).Select(i => ((int?)i, Mots.Energie(i)))];
    public static readonly (int, string)[] Efforts = [.. Enumerable.Range(1, 3).Select(i => (i, Mots.Effort(i)))];
    public static readonly (int, string)[] Ardeurs = [.. Enumerable.Range(1, 3).Select(i => (i, Mots.Ardeur(i)))];
    public static readonly (Lieu, string)[] Lieux = [.. Enum.GetValues<Lieu>().Select(l => (l, Mots.Nom(l)))];
    public static readonly (Compagnie, string)[] Compagnies = [.. Enum.GetValues<Compagnie>().Select(c => (c, Mots.Nom(c)))];
    public static readonly (Cout, string)[] Couts = [.. Enum.GetValues<Cout>().Select(c => (c, Mots.Nom(c)))];

    /// <summary>Une envie en une ligne : « 1 h, léger, dehors ».</summary>
    public static string Resume(Envie e)
    {
        var morceaux = new List<string> { Mots.Duree(e.Minutes), "effort " + Mots.Effort(e.Effort) };
        if (e.Lieu != Lieu.PeuImporte) morceaux.Add(Mots.Nom(e.Lieu));
        if (e.Compagnie != Compagnie.PeuImporte) morceaux.Add(Mots.Nom(e.Compagnie));
        if (e.Cout != Cout.Gratuit) morceaux.Add(Mots.Nom(e.Cout));
        return string.Join(", ", morceaux.Select((m, i) => i == 0 ? m : m.ToLower(Mots.Francais)));
    }
}
