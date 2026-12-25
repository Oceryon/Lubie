using System.Text.Json;
using System.Text.Json.Serialization;

namespace Lubie.Coeur;

/// <summary>Une donnée telle qu'elle est rangée : son genre, son identifiant, son contenu.</summary>
public sealed record Ligne(string Genre, string Id, string Json);

/// <summary>Là où dort le carnet : SQLite sur Android, IndexedDB dans un navigateur.</summary>
public interface IStockage
{
    Task<IReadOnlyList<Ligne>> LireTout();
    /// <summary>
    /// Tout le contenu en un seul JSON (un <see cref="Bloc"/>), bien plus rapide à lire quand chaque passage coûte cher.
    /// Vide si ce stockage ne sait pas le faire : le carnet se lit alors ligne par ligne.
    /// </summary>
    Task<byte[]?> LireEnBloc() => Task.FromResult<byte[]?>(null);
    /// <summary>Écrit toutes les lignes ou aucune.</summary>
    Task Ecrire(IReadOnlyList<Ligne> lignes);
    /// <summary>Remplace tout le contenu, d'un seul tenant.</summary>
    Task Remplacer(IReadOnlyList<Ligne> lignes);
}

/// <summary>Toutes les lignes d'un stockage, rangées par genre. Les noms des champs sont ceux des genres.</summary>
internal sealed record Bloc
{
    public List<Profil> Profil { get; set; } = [];
    public List<Envie> Envie { get; set; } = [];
    public List<Activite> Activite { get; set; } = [];
    public List<Humeur> Humeur { get; set; } = [];
    public List<Reglages> Reglages { get; set; } = [];
    /// <summary>Combien de lignes d'un genre que cette version ne connaît pas.</summary>
    public int Inconnues { get; set; }
}

/// <summary>Le fichier de sauvegarde, lisible par un humain.</summary>
public sealed record Sauvegarde
{
    /// <summary>L'ancien nom de l'appli, gardé pour que les sauvegardes déjà faites se relisent.</summary>
    public const string FormatAttendu = "thymos";
    public const int VersionConnue = 1;
    /// <summary>Le même fichier, chiffré par lubie.js : son contenu ne se lit qu'avec le mot de passe.</summary>
    public const string FormatProtege = "lubie-protegee";

    public string Format { get; set; } = "";
    public int Version { get; set; }
    public DateTimeOffset ExporteLe { get; set; }
    public List<Profil> Profils { get; set; } = [];
    public List<Envie> Envies { get; set; } = [];
    public List<Activite> Activites { get; set; } = [];
    public List<Humeur> Humeurs { get; set; } = [];
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true)]
[JsonSerializable(typeof(Profil))]
[JsonSerializable(typeof(Envie))]
[JsonSerializable(typeof(Activite))]
[JsonSerializable(typeof(Humeur))]
[JsonSerializable(typeof(Reglages))]
[JsonSerializable(typeof(Bloc))]
internal sealed partial class Json : JsonSerializerContext;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true, WriteIndented = true)]
[JsonSerializable(typeof(Sauvegarde))]
internal sealed partial class JsonLisible : JsonSerializerContext;

/// <summary>En mémoire seulement : pour les essais.</summary>
public sealed class StockageEnMemoire : IStockage
{
    private readonly Dictionary<(string, string), Ligne> _lignes = [];

    public Task<IReadOnlyList<Ligne>> LireTout() => Task.FromResult<IReadOnlyList<Ligne>>([.. _lignes.Values]);

    public Task Ecrire(IReadOnlyList<Ligne> lignes)
    {
        foreach (var l in lignes) _lignes[(l.Genre, l.Id)] = l;
        return Task.CompletedTask;
    }

    public Task Remplacer(IReadOnlyList<Ligne> lignes)
    {
        _lignes.Clear();
        return Ecrire(lignes);
    }
}
