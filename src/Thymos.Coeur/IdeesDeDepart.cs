namespace Thymos.Coeur;

/// <summary>De quoi ne pas commencer devant une page blanche. Rien n'entre dans la réserve sans avoir été choisi.</summary>
public static class IdeesDeDepart
{
    public static IReadOnlyList<Envie> Toutes { get; } =
    [
        Idee("Marcher sans but", Categorie.Bouger, 30, 1, Lieu.Dehors),
        Idee("Faire un tour à vélo", Categorie.Bouger, 60, 3, Lieu.Dehors),
        Idee("M'étirer dix minutes", Categorie.Bouger, 15, 1, Lieu.Maison),
        Idee("Aller nager", Categorie.Bouger, 120, 3, Lieu.Dehors, cout: Cout.Petit),
        Idee("Dessiner ce que j'ai sous les yeux", Categorie.Creer, 30, 1),
        Idee("Écrire une page", Categorie.Creer, 30, 2),
        Idee("Bricoler quelque chose d'utile", Categorie.Creer, 120, 2, Lieu.Maison),
        Idee("Cuisiner un plat jamais essayé", Categorie.Creer, 120, 2, Lieu.Maison, cout: Cout.Petit),
        Idee("Regarder un documentaire", Categorie.Apprendre, 60, 1, Lieu.Maison),
        Idee("Apprendre un morceau de musique", Categorie.Apprendre, 60, 2, Lieu.Maison),
        Idee("Lire un chapitre", Categorie.SeReposer, 30, 1),
        Idee("Faire une sieste", Categorie.SeReposer, 30, 1, Lieu.Maison),
        Idee("Écouter un album en entier, sans rien faire d'autre", Categorie.SeReposer, 60, 1, Lieu.Maison),
        Idee("Prendre un bain", Categorie.SeReposer, 30, 1, Lieu.Maison),
        Idee("Appeler quelqu'un que je n'ai pas vu depuis longtemps", Categorie.VoirDuMonde, 30, 1),
        Idee("Inviter des amis à dîner", Categorie.VoirDuMonde, 240, 3, Lieu.Maison, Compagnie.Accompagne, Cout.Petit),
        Idee("Boire un verre en terrasse", Categorie.VoirDuMonde, 60, 1, Lieu.Dehors, Compagnie.Accompagne, Cout.Petit),
        Idee("Explorer un quartier inconnu", Categorie.Decouvrir, 120, 2, Lieu.Dehors),
        Idee("Visiter un musée", Categorie.Decouvrir, 120, 2, Lieu.Dehors, cout: Cout.Petit),
        Idee("Partir en randonnée", Categorie.Decouvrir, 240, 3, Lieu.Dehors),
        Idee("Trier un tiroir", Categorie.ChezSoi, 30, 1, Lieu.Maison),
        Idee("M'occuper des plantes", Categorie.ChezSoi, 15, 1, Lieu.Maison),
        Idee("Sortir un jeu de société", Categorie.Jouer, 60, 1, Lieu.Maison, Compagnie.Accompagne),
        Idee("Reprendre un jeu laissé en plan", Categorie.Jouer, 60, 1, Lieu.Maison),
    ];

    private static Envie Idee(string titre, Categorie categorie, int minutes, int effort,
        Lieu lieu = Lieu.PeuImporte, Compagnie compagnie = Compagnie.PeuImporte, Cout cout = Cout.Gratuit) => new()
    {
        Titre = titre, Categorie = categorie, Minutes = minutes, Effort = effort, Lieu = lieu, Compagnie = compagnie, Cout = cout,
    };
}
