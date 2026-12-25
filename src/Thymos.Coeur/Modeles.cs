namespace Thymos.Coeur;

public enum Lieu { PeuImporte, Maison, Dehors }

public enum Compagnie { PeuImporte, Seul, Accompagne }

public enum Cout { Gratuit, Petit, Important }

public enum Categorie { Bouger, Creer, Apprendre, SeReposer, VoirDuMonde, Decouvrir, ChezSoi, Jouer }

public enum Etat { Prevue, EnCours, Faite }

public enum Theme { Auto, Clair, Sombre }

/// <summary>
/// Ce que toute donnée porte. L'identifiant unique, la date de modification et la marque de suppression
/// permettent de fusionner deux copies du carnet sans serveur : c'est le socle du futur partage.
/// </summary>
public abstract record Fiche
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");
    public DateTimeOffset CreeLe { get; init; }
    public DateTimeOffset ModifieLe { get; init; }
    public bool Supprimee { get; init; }
}

/// <summary>Une donnée qui appartient à quelqu'un.</summary>
public abstract record FicheDeProfil : Fiche
{
    public string ProfilId { get; init; } = "";
}

public sealed record Profil : Fiche
{
    public string Nom { get; init; } = "";
}

public sealed record Envie : FicheDeProfil
{
    public string Titre { get; init; } = "";
    public string Note { get; init; } = "";
    public Categorie Categorie { get; init; } = Categorie.Decouvrir;
    public int Minutes { get; init; } = 60;
    /// <summary>Énergie demandée, de 1 (presque rien) à 3 (beaucoup).</summary>
    public int Effort { get; init; } = 2;
    /// <summary>À quel point on en a envie, de 1 à 3.</summary>
    public int Ardeur { get; init; } = 2;
    public Lieu Lieu { get; init; }
    public Compagnie Compagnie { get; init; }
    public Cout Cout { get; init; }
    /// <summary>Faux pour une envie qu'on ne fait qu'une fois : elle quitte la réserve une fois réalisée.</summary>
    public bool Renouvelable { get; init; } = true;
    public bool Realisee { get; init; }
    /// <summary>« Pas aujourd'hui » : l'envie n'est plus proposée avant cette date.</summary>
    public DateTimeOffset? ReporteeJusquA { get; init; }
}

public sealed record Activite : FicheDeProfil
{
    public string? EnvieId { get; init; }
    public string Titre { get; init; } = "";
    public string Note { get; init; } = "";
    public Categorie Categorie { get; init; } = Categorie.Decouvrir;
    public Etat Etat { get; init; }
    public DateOnly? PrevueLe { get; init; }
    public DateTimeOffset? DebutLe { get; init; }
    public DateTimeOffset? FinLe { get; init; }
    public int? HumeurAvant { get; init; }
    public int? HumeurApres { get; init; }
}

public sealed record Humeur : FicheDeProfil
{
    public DateTimeOffset Le { get; init; }
    /// <summary>De 1 (au plus bas) à 5 (au plus haut).</summary>
    public int Niveau { get; init; } = 3;
    /// <summary>De 1 à 3 ; absente quand l'humeur est relevée après une activité.</summary>
    public int? Energie { get; init; }
    public string Note { get; init; } = "";
    public string? ActiviteId { get; init; }
}

/// <summary>Propre à l'appareil : ni exporté, ni partagé.</summary>
public sealed record Reglages
{
    public string ProfilActif { get; init; } = "";
    public Theme Theme { get; init; }
}
