using System.Text.Json;
using System.Text.Json.Serialization;

namespace Thymos.Coeur;

/// <summary>Une donnée telle qu'elle est rangée : son genre, son identifiant, son contenu.</summary>
public sealed record Ligne(string Genre, string Id, string Json);

/// <summary>Là où dort le carnet : SQLite sur Android, IndexedDB dans un navigateur.</summary>
public interface IStockage
{
    Task<IReadOnlyList<Ligne>> LireTout();
    /// <summary>Écrit toutes les lignes ou aucune.</summary>
    Task Ecrire(IReadOnlyList<Ligne> lignes);
    /// <summary>Remplace tout le contenu, d'un seul tenant.</summary>
    Task Remplacer(IReadOnlyList<Ligne> lignes);
}

/// <summary>Le fichier de sauvegarde, lisible par un humain.</summary>
public sealed record Sauvegarde
{
    public const string FormatAttendu = "thymos";
    public const int VersionConnue = 1;

    public string Format { get; init; } = "";
    public int Version { get; init; }
    public DateTimeOffset ExporteLe { get; init; }
    public List<Profil> Profils { get; init; } = [];
    public List<Envie> Envies { get; init; } = [];
    public List<Activite> Activites { get; init; } = [];
    public List<Humeur> Humeurs { get; init; } = [];
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true)]
[JsonSerializable(typeof(Profil))]
[JsonSerializable(typeof(Envie))]
[JsonSerializable(typeof(Activite))]
[JsonSerializable(typeof(Humeur))]
[JsonSerializable(typeof(Reglages))]
[JsonSerializable(typeof(Ligne[]))]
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
