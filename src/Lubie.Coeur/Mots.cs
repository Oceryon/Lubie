using System.Globalization;

namespace Lubie.Coeur;

/// <summary>Les mots de l'interface qui dépendent d'une donnée.</summary>
public static class Mots
{
    public static readonly CultureInfo Francais = CultureInfo.GetCultureInfo("fr-FR");

    public static string Humeur(int niveau) => niveau switch
    {
        1 => "Au plus bas",
        2 => "Pas terrible",
        3 => "Ça va",
        4 => "Bien",
        _ => "Au plus haut",
    };

    public static string Energie(int niveau) => niveau switch { 1 => "À plat", 2 => "Correcte", _ => "À revendre" };

    public static string Effort(int niveau) => niveau switch { 1 => "Léger", 2 => "Moyen", _ => "Soutenu" };

    public static string Ardeur(int niveau) => niveau switch { 1 => "Un peu", 2 => "Bien", _ => "Très" };

    public static string Nom(Categorie c) => c switch
    {
        Categorie.Bouger => "Bouger",
        Categorie.Creer => "Créer",
        Categorie.Apprendre => "Apprendre",
        Categorie.SeReposer => "Se reposer",
        Categorie.VoirDuMonde => "Voir du monde",
        Categorie.Decouvrir => "Découvrir",
        Categorie.ChezSoi => "Chez soi",
        _ => "Jouer",
    };

    public static string Nom(Lieu l) => l switch { Lieu.Maison => "À la maison", Lieu.Dehors => "Dehors", _ => "Peu importe" };

    public static string Nom(Compagnie c) => c switch { Compagnie.Seul => "En solo", Compagnie.Accompagne => "À plusieurs", _ => "Peu importe" };

    public static string Nom(Cout c) => c switch { Cout.Gratuit => "Gratuit", Cout.Petit => "Petit budget", _ => "Gros budget" };

    public static string Nom(Creneau c) => c switch { Creneau.Matin => "Le matin", Creneau.ApresMidi => "L'après-midi", Creneau.Soir => "Le soir", _ => "Peu importe" };

    public static readonly IReadOnlyList<Causes> ToutesLesCauses = [.. Enum.GetValues<Causes>().Where(c => c != Causes.Aucune)];

    public static string Nom(Causes c) => c switch
    {
        Causes.Sommeil => "Sommeil",
        Causes.Travail => "Travail",
        Causes.Famille => "Famille",
        Causes.Amis => "Amis",
        Causes.Sante => "Santé",
        Causes.Argent => "Argent",
        Causes.Meteo => "Météo",
        _ => "Actualité",
    };

    /// <summary>« Sommeil, travail » ; vide s'il n'y en a pas.</summary>
    public static string Noms(Causes causes) =>
        string.Join(", ", ToutesLesCauses.Where(c => causes.HasFlag(c)).Select((c, i) => i == 0 ? Nom(c) : Nom(c).ToLower(Francais)));

    public static string Rythme(int jours) => jours switch { 7 => "Chaque semaine", 14 => "Toutes les 2 semaines", 30 => "Chaque mois", 90 => "Chaque saison", _ => $"Tous les {jours} jours" };

    /// <summary>Ce qu'il reste avant une date limite.</summary>
    public static string Reste(int jours) => jours switch { 0 => "c'est le dernier jour", 1 => "ça finit demain", _ => $"plus que {jours} jours" };

    public static string Duree(int minutes) => minutes switch
    {
        < 60 => $"{minutes} min",
        240 => "Demi-journée",
        >= 480 => "Journée",
        _ when minutes % 60 == 0 => $"{minutes / 60} h",
        _ => $"{minutes / 60} h {minutes % 60:00}",
    };

    /// <summary>Une durée écoulée, arrondie : « 3 semaines ».</summary>
    public static string Depuis(int jours) => jours switch
    {
        <= 1 => "1 jour",
        < 14 => $"{jours} jours",
        < 60 => $"{jours / 7} semaines",
        < 730 => $"{jours / 30} mois",
        _ => $"{jours / 365} ans",
    };

    public static string Jour(DateOnly jour, DateOnly aujourdhui) => (jour.DayNumber - aujourdhui.DayNumber) switch
    {
        0 => "Aujourd'hui",
        1 => "Demain",
        -1 => "Hier",
        _ => Majuscule(Date(jour, aujourdhui)),
    };

    /// <summary>« jeudi 1er janvier », et l'année si ce n'est pas celle d'aujourd'hui.</summary>
    public static string Date(DateOnly jour, DateOnly? aujourdhui = null) =>
        $"{NomDuJour(jour.DayOfWeek)} {(jour.Day == 1 ? "1er" : jour.Day)} {jour.ToString("MMMM", Francais)}{(jour.Year == aujourdhui?.Year ? "" : $" {jour.Year}")}";

    public static string NomDuJour(DayOfWeek jour) => Francais.DateTimeFormat.GetDayName(jour);

    public static string Compte(int nombre, string un, string plusieurs) => $"{nombre} {(nombre > 1 ? plusieurs : un)}";

    public static string Minuscule(string texte) => char.ToLower(texte[0], Francais) + texte[1..];

    public static string Majuscule(string texte) => char.ToUpper(texte[0], Francais) + texte[1..];
}
