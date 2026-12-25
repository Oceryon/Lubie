namespace Lubie.Coeur;

public enum Lieu { PeuImporte, Maison, Dehors }

public enum Compagnie { PeuImporte, Seul, Accompagne }

public enum Cout { Gratuit, Petit, Important }

/// <summary>Le moment de la journée. Le soir va jusqu'à cinq heures du matin.</summary>
public enum Creneau { PeuImporte, Matin, ApresMidi, Soir }

public enum Categorie { Bouger, Creer, Apprendre, SeReposer, VoirDuMonde, Decouvrir, ChezSoi, Jouer }

public enum Etat { Prevue, EnCours, Faite }

public enum Theme { Auto, Clair, Sombre }

/// <summary>
/// Ce que toute donnée porte. L'identifiant unique, la date de modification et la marque de suppression
/// permettent de fusionner deux copies du carnet sans serveur : c'est le socle du futur partage.
/// Les champs sont en « set », jamais en « init » : sinon la lecture du JSON remplace par zéro la valeur par défaut
/// d'un champ absent. Le reste du code ne les modifie pas, il copie avec « with ».
/// </summary>
public abstract record Fiche
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public DateTimeOffset CreeLe { get; set; }
    public DateTimeOffset ModifieLe { get; set; }
    public bool Supprimee { get; set; }
}

/// <summary>Une donnée qui appartient à quelqu'un.</summary>
public abstract record FicheDeProfil : Fiche
{
    public string ProfilId { get; set; } = "";
}

public sealed record Profil : Fiche
{
    public string Nom { get; set; } = "";
}

public sealed record Envie : FicheDeProfil
{
    public string Titre { get; set; } = "";
    public string Note { get; set; } = "";
    public Categorie Categorie { get; set; } = Categorie.Decouvrir;
    public int Minutes { get; set; } = 60;
    /// <summary>Énergie demandée, de 1 (presque rien) à 3 (beaucoup).</summary>
    public int Effort { get; set; } = 2;
    /// <summary>À quel point on en a envie, de 1 à 3.</summary>
    public int Ardeur { get; set; } = 2;
    public Lieu Lieu { get; set; }
    public Compagnie Compagnie { get; set; }
    public Cout Cout { get; set; }
    /// <summary>Faux pour une envie qu'on ne fait qu'une fois : elle quitte la réserve une fois réalisée.</summary>
    public bool Renouvelable { get; set; } = true;
    public bool Realisee { get; set; }
    /// <summary>« Pas aujourd'hui » : l'envie n'est plus proposée avant cette date.</summary>
    public DateTimeOffset? ReporteeJusquA { get; set; }
    /// <summary>Combien de fois « Pas aujourd'hui » depuis la dernière fois qu'elle a été faite.</summary>
    public int Reports { get; set; }
    public Creneau Creneau { get; set; }
    /// <summary>Le dernier jour possible, pour une exposition ou une saison. Passé ce jour, l'envie n'est plus proposée.</summary>
    public DateOnly? JusquAu { get; set; }

    /// <summary>Le plus petit geste pour s'y mettre : « sortir le tapis ».</summary>
    public string PremierPas { get; set; } = "";

    /// <summary>Tous les combien de jours on aimerait la refaire ; vide pour « quand ça vient ».</summary>
    public int? Rythme { get; set; }

    /// <summary>Les rythmes proposés, en jours.</summary>
    public static IReadOnlyList<int> Rythmes { get; } = [7, 14, 30, 90];

    /// <summary>Les durées proposées.</summary>
    public static IReadOnlyList<int> Durees { get; } = [15, 30, 60, 120, 240, 480];
}

public sealed record Activite : FicheDeProfil
{
    public string? EnvieId { get; set; }
    public string Titre { get; set; } = "";
    public string Note { get; set; } = "";
    public Categorie Categorie { get; set; } = Categorie.Decouvrir;
    public Etat Etat { get; set; }
    public DateOnly? PrevueLe { get; set; }
    public DateTimeOffset? DebutLe { get; set; }
    public DateTimeOffset? FinLe { get; set; }
    /// <summary>Vrai quand on l'a terminée après coup : l'heure de fin est une supposition, la durée ne se mesure pas.</summary>
    public bool FinEstimee { get; set; }
    public int? HumeurAvant { get; set; }
    public int? HumeurApres { get; set; }
}

public sealed record Humeur : FicheDeProfil
{
    public DateTimeOffset Le { get; set; }
    /// <summary>De 1 (au plus bas) à 5 (au plus haut).</summary>
    public int Niveau { get; set; } = 3;
    /// <summary>De 1 à 3 ; absente quand l'humeur est relevée après une activité.</summary>
    public int? Energie { get; set; }
    public string Note { get; set; } = "";
    public Causes Causes { get; set; }
    public string? ActiviteId { get; set; }
}

/// <summary>Propre à l'appareil : ni exporté, ni partagé.</summary>
public sealed record Reglages
{
    public string ProfilActif { get; set; } = "";
    public Theme Theme { get; set; }
    /// <summary>Le dernier fichier de sauvegarde remis, ou celui qui a servi à remplir cet appareil.</summary>
    public DateTimeOffset? DerniereSauvegardeLe { get; set; }
    public DateTimeOffset? RappelReporteJusquA { get; set; }
    /// <summary>Rappeler un bon moment quand l'humeur est basse.</summary>
    public bool BonsMoments { get; set; } = true;
    /// <summary>La dernière version dont les nouveautés ont été montrées, ou celle de l'installation.</summary>
    public string VersionVue { get; set; } = "";
}
