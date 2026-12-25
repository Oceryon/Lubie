using System.Reflection;

namespace Lubie.Coeur;

/// <summary>Un changement : son nom, en gras dans NOUVEAUTES.md, et ce qu'il apporte. Le nom peut manquer.</summary>
public sealed record Nouveaute(string Nom, string Texte);

/// <summary>Ce qui change dans la version installée, lu dans NOUVEAUTES.md, embarqué avec le cœur : un seul texte à tenir à jour.</summary>
public static class Nouveautes
{
    public static string Version { get; } = typeof(Nouveautes).Assembly.GetName().Version?.ToString(3) ?? "";

    private static IReadOnlyList<Nouveaute>? _cetteVersion;
    public static IReadOnlyList<Nouveaute> CetteVersion => _cetteVersion ??= Lire(Fichier(), Version);

    private static string Fichier()
    {
        using var flux = Assembly.GetExecutingAssembly().GetManifestResourceStream("NOUVEAUTES.md");
        if (flux is null) return "";
        using var lecteur = new StreamReader(flux);
        // Une fin de ligne ne doit pas séparer un guillemet, un deux-points ou un point d'interrogation de son mot.
        return lecteur.ReadToEnd().Replace("« ", "«\u00a0").Replace(" »", "\u00a0»").Replace(" :", "\u00a0:").Replace(" ?", "\u00a0?");
    }

    /// <summary>Les points de la section d'une version ; vide si elle n'en a pas.</summary>
    public static IReadOnlyList<Nouveaute> Lire(string fichier, string version) =>
    [
        .. fichier.ReplaceLineEndings("\n").Split('\n')
            .SkipWhile(l => l != $"## {version}").Skip(1).TakeWhile(l => !l.StartsWith("## ", StringComparison.Ordinal))
            .Where(l => l.StartsWith("- ", StringComparison.Ordinal)).Select(l => Decouper(l[2..])),
    ];

    private static Nouveaute Decouper(string ligne)
    {
        if (ligne.Split("**", 3) is not ["", var nom, var reste]) return new("", ligne.Replace("**", ""));
        reste = reste.Replace("**", "").TrimStart(' ', '\u00a0', ':', '.');
        return new(nom.TrimEnd('.', ' '), reste.Length == 0 ? "" : Mots.Majuscule(reste));
    }
}
