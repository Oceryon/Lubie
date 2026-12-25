using System.Globalization;
using System.Text.RegularExpressions;

namespace Lubie.Coeur;

public sealed record Morceau(string Texte, string? Lien);

/// <summary>Ce qui lit du texte libre : une note, une recherche, un texte reçu d'une autre appli.</summary>
public static partial class Textes
{
    [GeneratedRegex(@"https?://[^\s<>""«»]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Adresse();

    /// <summary>Découpe une note pour que ses liens s'ouvrent. Seuls http et https en sont.</summary>
    public static IReadOnlyList<Morceau> Decouper(string texte)
    {
        var morceaux = new List<Morceau>();
        var debut = 0;
        foreach (Match m in Adresse().Matches(texte))
        {
            var lien = SansPonctuation(m.Value);
            if (!Uri.TryCreate(lien, UriKind.Absolute, out _)) continue;
            if (m.Index > debut) morceaux.Add(new(texte[debut..m.Index], null));
            morceaux.Add(new(lien, lien));
            debut = m.Index + lien.Length;
        }
        if (debut < texte.Length) morceaux.Add(new(texte[debut..], null));
        return morceaux;
    }

    /// <summary>Le point qui finit la phrase n'est pas dans l'adresse ; une parenthèse ouverte dans l'adresse, si.</summary>
    private static string SansPonctuation(string lien)
    {
        lien = lien.TrimEnd('.', ',', ';', ':', '!', '?', '\'');
        return lien.EndsWith(')') && !lien.Contains('(') ? lien.TrimEnd(')') : lien;
    }

    /// <summary>Vrai si tous les mots cherchés y sont, sans regarder accents ni majuscules.</summary>
    public static bool Contient(string texte, string recherche) => recherche
        .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .All(mot => Mots.Francais.CompareInfo.IndexOf(texte, mot, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0);

    /// <summary>Vrai pour deux noms qui ne diffèrent que par les accents, les majuscules ou les espaces.</summary>
    public static bool Pareils(string un, string autre) =>
        Mots.Francais.CompareInfo.Compare(Serrer(un), Serrer(autre), CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) == 0;

    private static string Serrer(string texte) => string.Join(' ', texte.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    [GeneratedRegex(@"^\s*(?:[-*+•·–]\s+|\d{1,3}[.)]\s+|[☐□]\s*)?(?:\[(?<etat>[ xX]?)\]\s*)?", RegexOptions.CultureInvariant)]
    private static partial Regex Puce();

    /// <summary>Une envie par ligne, d'après une liste collée. Les puces sautent, les lignes déjà cochées aussi.</summary>
    public static IReadOnlyList<Envie> Liste(string texte)
    {
        const int maximum = 200;
        var envies = new List<Envie>();
        foreach (var ligne in texte.Split('\n'))
        {
            var puce = Puce().Match(ligne);
            var reste = ligne[puce.Length..].Trim();
            if (reste.Length == 0 || reste[0] is '☑' or '✓' or '✔' or '✅' || puce.Groups["etat"].Value is "x" or "X") continue;
            var envie = EnvieRecue(null, reste);
            // Une adresse seule sur sa ligne garde son lien ; sinon le nom suffit.
            if (envies.All(e => !Pareils(e.Titre, envie.Titre) || e.Note != envie.Note)) envies.Add(envie);
            if (envies.Count == maximum) break;
        }
        return envies;
    }

    /// <summary>Une envie à relire, d'après ce qu'une autre appli a partagé : un nom court, et tout le reste en note.</summary>
    public static Envie EnvieRecue(string? sujet, string? texte)
    {
        const int titreMaximum = 120;
        texte = (texte ?? "").Trim();
        var titre = (sujet ?? "").Trim();
        if (titre.Length == 0)
            titre = Adresse().Replace(texte, "").Split('\n').Select(l => l.Trim(' ', '\r', '\t', '-', ':', ',')).FirstOrDefault(l => l.Length > 0) ?? "";
        if (titre.Length == 0 && Adresse().Match(texte) is { Success: true } m && Uri.TryCreate(m.Value, UriKind.Absolute, out var adresse))
            titre = adresse.Host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? adresse.Host[4..] : adresse.Host;
        if (titre.Length > titreMaximum)
        {
            // Rien ne se perd : le texte entier va dans la note.
            if (texte.Length == 0) texte = titre;
            titre = titre[..titreMaximum].TrimEnd();
        }
        return new Envie { Titre = titre, Note = texte == titre ? "" : texte };
    }
}
