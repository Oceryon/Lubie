using System.Text;

namespace Lubie.Coeur;

/// <summary>Le journal en texte simple, pour le relire ailleurs, l'imprimer ou l'apporter à quelqu'un.</summary>
public static class JournalEnTexte
{
    /// <param name="nom">Le nom du profil, quand il y en a plusieurs.</param>
    /// <param name="heure">L'heure d'une entrée, ou rien si elle n'est pas connue.</param>
    public static string Ecrire(IReadOnlyList<JourDeJournal> jours, string? nom, bool avecLesNotes, Func<Entree, string?> heure)
    {
        var texte = new StringBuilder(nom is null ? "Journal\n" : $"Journal de {nom}\n");
        if (jours.Count == 0) return texte.Append("\nRien sur cette période.\n").ToString();
        texte.Append($"Du {Mots.Date(jours[^1].Jour)} au {Mots.Date(jours[0].Jour)}\n");
        // Un journal se lit dans l'ordre du temps, alors que l'écran montre d'abord le plus récent.
        foreach (var jour in jours.Reverse())
        {
            texte.Append($"\n{Mots.Majuscule(Mots.Date(jour.Jour))}\n");
            foreach (var entree in jour.Entrees.Reverse())
            {
                texte.Append($"  {heure(entree) ?? "",-5}  {Dire(entree, avecLesNotes)}\n");
                var note = entree.Humeur?.Note ?? entree.Activite?.Note ?? "";
                if (!avecLesNotes) continue;
                foreach (var ligne in note.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)) texte.Append($"         {ligne}\n");
            }
        }
        return texte.ToString();
    }

    private static string Dire(Entree entree, bool avecLesCauses) => entree switch
    {
        { Humeur: { } h } => $"Humeur : {Bas(Mots.Humeur(h.Niveau))}{(h.Energie is { } e ? $", énergie {Bas(Mots.Energie(e))}" : "")}{(avecLesCauses && h.Causes != Causes.Aucune ? $" ({Bas(Mots.Noms(h.Causes))})" : "")}",
        { Activite: { HumeurAvant: { } avant, HumeurApres: { } apres } a } => $"{a.Titre} (humeur : {Bas(Mots.Humeur(avant))}, puis {Bas(Mots.Humeur(apres))})",
        { Activite: { HumeurApres: { } apres } a } => $"{a.Titre} (humeur après : {Bas(Mots.Humeur(apres))})",
        _ => entree.Activite!.Titre,
    };

    private static string Bas(string mots) => mots.ToLower(Mots.Francais);
}
