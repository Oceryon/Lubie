namespace Lubie.Coeur;

/// <summary>Ce que la personne vit maintenant, et ce dont elle dispose.</summary>
public sealed record Contexte
{
    /// <summary>À l'heure de la personne : le jour et le moment de la journée en viennent.</summary>
    public required DateTimeOffset Maintenant { get; init; }
    public DateOnly Jour => DateOnly.FromDateTime(Maintenant.DateTime);
    public Creneau Creneau => Maintenant.Hour switch { >= 5 and < 12 => Creneau.Matin, >= 12 and < 18 => Creneau.ApresMidi, _ => Creneau.Soir };
    public int? Humeur { get; init; }
    public int Energie { get; init; } = 2;
    public int Minutes { get; init; } = 60;
    public Lieu Lieu { get; init; }
    public Compagnie Compagnie { get; init; }
    public bool GratuitSeulement { get; init; }
    /// <summary>Envies déjà montrées : « Autres idées » passe aux suivantes.</summary>
    public IReadOnlySet<string> DejaVues { get; init; } = new HashSet<string>();
}

public sealed record Suggestion(Envie Envie, double Score, IReadOnlyList<string> Raisons);

public enum Obstacle { Duree, Energie, Lieu, Compagnie, Cout, Creneau, Reportee, DejaPrevue, Passee }

public sealed record Propositions(IReadOnlyList<Suggestion> Suggestions, IReadOnlyDictionary<Obstacle, int> Ecartees, bool ResteDesIdees);

/// <summary>
/// Choisit quoi proposer. Que des règles lisibles : chaque point du score vient d'une ligne de ce fichier,
/// et les raisons affichées sont celles qui ont compté.
/// </summary>
public static class Moteur
{
    public const int NombreDeSuggestions = 3;
    /// <summary>En dessous, la date limite d'une envie se dit et la fait remonter.</summary>
    public const int JoursDUrgence = 14;

    public static Propositions Proposer(IEnumerable<Envie> envies, IReadOnlyList<Activite> activites, Contexte contexte)
    {
        var ecartees = new Dictionary<Obstacle, int>();
        var candidates = new List<Suggestion>();
        var parEnvie = activites.Where(a => a.EnvieId is not null).ToLookup(a => a.EnvieId!);
        var effetParCategorie = activites.ToLookup(a => a.Categorie).ToDictionary(g => g.Key, g => Effet.De(g));

        foreach (var envie in envies.Where(e => !e.Supprimee && !e.Realisee))
        {
            var siennes = parEnvie[envie.Id].ToList();
            if (CeQuiEmpeche(envie, siennes, contexte) is { } obstacle)
            {
                ecartees[obstacle] = ecartees.GetValueOrDefault(obstacle) + 1;
                continue;
            }
            candidates.Add(Noter(envie, siennes, effetParCategorie.GetValueOrDefault(envie.Categorie, Effet.Aucun), contexte));
        }

        var nouvelles = candidates.Where(s => !contexte.DejaVues.Contains(s.Envie.Id)).ToList();
        var retenues = Varier(nouvelles);
        return new Propositions(retenues, ecartees, candidates.Count > retenues.Count);
    }

    private static Obstacle? CeQuiEmpeche(Envie envie, List<Activite> siennes, Contexte c)
    {
        if (siennes.Any(a => a.Etat is Etat.Prevue or Etat.EnCours)) return Obstacle.DejaPrevue;
        if (envie.JusquAu < c.Jour) return Obstacle.Passee;
        if (envie.ReporteeJusquA > c.Maintenant) return Obstacle.Reportee;
        if (envie.Creneau != Creneau.PeuImporte && envie.Creneau != c.Creneau) return Obstacle.Creneau;
        if (envie.Minutes > c.Minutes) return Obstacle.Duree;
        if (envie.Effort - c.Energie >= 2) return Obstacle.Energie;
        if (c.Lieu != Lieu.PeuImporte && envie.Lieu != Lieu.PeuImporte && envie.Lieu != c.Lieu) return Obstacle.Lieu;
        if (c.Compagnie != Compagnie.PeuImporte && envie.Compagnie != Compagnie.PeuImporte && envie.Compagnie != c.Compagnie) return Obstacle.Compagnie;
        if (c.GratuitSeulement && envie.Cout != Cout.Gratuit) return Obstacle.Cout;
        return null;
    }

    private static Suggestion Noter(Envie envie, List<Activite> siennes, Effet effetCategorie, Contexte c)
    {
        var score = 0.0;
        // Chaque raison garde les points qu'elle a rapportés : on n'affiche que les plus fortes.
        var raisons = new List<(double Points, string Texte)>();

        void Compter(double points, string? raison = null)
        {
            score += points;
            if (raison is not null && points > 0) raisons.Add((points, raison));
        }

        // L'énergie : ce qui demande autant qu'on en a, ou moins.
        if (envie.Effort > c.Energie) Compter(-1.5);
        else if (envie.Effort == c.Energie) Compter(1.0, c.Energie switch { 1 => "peu d'effort demandé", 3 => "à la hauteur de ton énergie", _ => null });
        else Compter(0.5, envie.Effort == 1 && c.Humeur is <= 2 ? "facile à lancer" : null);

        // Le premier pas : quand l'énergie ou le moral manque, savoir par quoi commencer suffit souvent.
        if (envie.PremierPas.Length > 0 && (c.Energie == 1 || c.Humeur is <= 2)) Compter(0.6, "tu sais par quoi commencer");

        // L'élan : à quel point on en a envie.
        Compter(0.6 * (envie.Ardeur - 1), envie.Ardeur == 3 ? "tu en as très envie" : null);

        // La date limite : plus elle approche, plus l'envie remonte.
        if (envie.JusquAu is { } limite && limite.DayNumber - c.Jour.DayNumber is var reste && reste <= JoursDUrgence)
            Compter(2.0 * (1 - reste / (JoursDUrgence + 1.0)), Mots.Reste(reste));

        // Les reports : repoussée encore et encore, elle laisse la place, sans disparaître.
        Compter(-0.25 * Math.Min(4, envie.Reports));

        // L'attente : une envie qui dort remonte doucement, jusqu'à un mois et demi.
        var derniere = siennes.Where(a => a.Etat == Etat.Faite && a.FinLe is not null).Select(a => a.FinLe!.Value).DefaultIfEmpty().Max();
        var faite = derniere != default;
        var jours = Math.Max(0, (int)(c.Maintenant - (faite ? derniere : envie.CreeLe)).TotalDays);
        Compter(Math.Min(1.5, jours / 30.0),
            jours < 14 ? null : faite ? $"pas refaite depuis {Mots.Depuis(jours)}" : $"elle attend depuis {Mots.Depuis(jours)}");
        if (faite && jours < 2) Compter(-2);
        else if (faite && jours < 7) Compter(-0.7);

        // Le rythme voulu : son tour revient, ou elle peut attendre. Rien ne compte les fois manquées.
        if (envie.Rythme is { } rythme && faite)
        {
            if (jours >= rythme) Compter(Math.Min(2.0, 1.0 + (double)(jours - rythme) / rythme), "c'est son tour");
            else if (jours < rythme * 0.6) Compter(-1.0);
        }

        // Ce qui a réussi : son propre passé d'abord, celui de sa catégorie sinon. Compte davantage quand ça ne va pas.
        var poids = c.Humeur is <= 2 ? 1.6 : 1.0;
        var effet = Effet.De(siennes);
        if (effet.Fois > 0)
            Compter(poids * effet.Prudent, effet.Parlant ? $"ton humeur est montée {effet.Hausses} fois sur {effet.Fois}" : null);
        else if (effetCategorie.Parlant)
            Compter(poids * 0.5 * effetCategorie.Prudent, effetCategorie.Moyenne >= 0.5 ? $"« {Mots.Nom(envie.Categorie)} » te réussit" : null);

        // Le temps : à choisir, autant le remplir.
        Compter(0.6 * envie.Minutes / Math.Max(1, c.Minutes));

        // Un peu de hasard, le même toute la journée, pour que l'écran ne change pas à chaque ouverture.
        Compter(0.6 * Hasard(envie.Id, c.Maintenant));

        var textes = raisons.OrderByDescending(r => r.Points).Take(2).Select(r => r.Texte).ToList();
        return new Suggestion(envie, score, textes);
    }

    /// <summary>Prend les meilleures, en évitant trois idées du même genre.</summary>
    private static List<Suggestion> Varier(List<Suggestion> candidates)
    {
        var choisies = new List<Suggestion>();
        while (choisies.Count < NombreDeSuggestions && candidates.Count > 0)
        {
            var meilleure = candidates
                .OrderByDescending(s => s.Score - 0.8 * choisies.Count(x => x.Envie.Categorie == s.Envie.Categorie))
                .ThenBy(s => s.Envie.Id, StringComparer.Ordinal)
                .First();
            choisies.Add(meilleure);
            candidates.Remove(meilleure);
        }
        return choisies;
    }

    /// <summary>Un nombre entre 0 et 1, fixe pour une envie et un jour (FNV-1a : GetHashCode change à chaque lancement).</summary>
    internal static double Hasard(string id, DateTimeOffset maintenant)
    {
        var empreinte = 2166136261u;
        foreach (var lettre in $"{id}{maintenant:yyyyMMdd}")
            empreinte = unchecked((empreinte ^ lettre) * 16777619u);
        return (empreinte ^ (empreinte >> 15)) % 1000 / 1000.0;
    }
}
