using System.Text;
using System.Text.Json;
using Lubie.Coeur;
using static Lubie.Tests.Fabrique;

namespace Lubie.Tests;

/// <summary>Un stockage qui se lit d'un seul bloc, comme celui du navigateur.</summary>
internal sealed class StockageEnBloc(IStockage dedans, bool casse = false) : IStockage
{
    public int LecturesParLigne { get; private set; }

    public Task<IReadOnlyList<Ligne>> LireTout()
    {
        LecturesParLigne++;
        return dedans.LireTout();
    }

    public async Task<byte[]?> LireEnBloc()
    {
        string[] connus = ["profil", "envie", "activite", "humeur", "reglages"];
        var lignes = await dedans.LireTout();
        var genres = connus.Select(g => $"\"{g}\":[{string.Join(',', lignes.Where(l => l.Genre == g).Select(l => l.Json))}{(casse && g == "envie" ? ",{\"minutes\":\"x\"}" : "")}]");
        return Encoding.UTF8.GetBytes($"{{{string.Join(',', genres)},\"inconnues\":{lignes.Count(l => !connus.Contains(l.Genre))}}}");
    }

    public Task Ecrire(IReadOnlyList<Ligne> lignes) => dedans.Ecrire(lignes);
    public Task Remplacer(IReadOnlyList<Ligne> lignes) => dedans.Remplacer(lignes);
}

public class LectureEnBlocTests
{
    [Fact]
    public async Task Le_bloc_rend_le_meme_carnet()
    {
        var (carnet, horloge, stockage) = await Ouvrir();
        await carnet.Enregistrer(new Envie { Titre = "Forêt", Note = "« à côté »" });
        await carnet.AjouterLibre("Sieste", Categorie.SeReposer, carnet.Aujourdhui, true, 4);
        await carnet.NoterHumeur(2, 1, "mal dormi", Causes.Sommeil | Causes.Travail);
        await carnet.ChangerDeTheme(Theme.Sombre);
        await stockage.Ecrire([new Ligne("futur", "1", "{}")]);

        var bloc = new StockageEnBloc(stockage);
        var relu = await Rouvrir(bloc, horloge);
        Assert.Equal(0, bloc.LecturesParLigne);
        Assert.Equal(carnet.Envies, relu.Envies);
        Assert.Equal(carnet.Activites, relu.Activites);
        Assert.Equal(carnet.Humeurs, relu.Humeurs);
        Assert.Equal(carnet.Reglages, relu.Reglages);
        Assert.Equal(1, relu.LignesIllisibles);
    }

    [Fact]
    public async Task Une_fiche_illisible_ne_coute_qu_elle()
    {
        var (carnet, horloge, stockage) = await Ouvrir();
        await carnet.Enregistrer(new Envie { Titre = "Forêt" });
        await stockage.Ecrire([new Ligne("envie", "abimee", "{\"minutes\":\"x\"}")]);
        var bloc = new StockageEnBloc(stockage);
        var relu = await Rouvrir(bloc, horloge);
        Assert.Equal(1, bloc.LecturesParLigne);
        Assert.Equal("Forêt", Assert.Single(relu.Envies).Titre);
        Assert.Equal(1, relu.LignesIllisibles);
        Assert.Single(relu.Profils);
    }

    [Fact]
    public async Task Un_bloc_vide_ouvre_un_carnet_neuf()
    {
        var carnet = await Rouvrir(new StockageEnBloc(new StockageEnMemoire()), new Horloge(Midi));
        Assert.Equal("Moi", Assert.Single(carnet.Profils).Nom);
    }
}

public class CausesTests
{
    [Fact]
    public async Task Les_causes_se_gardent_se_corrigent_et_s_effacent()
    {
        var (carnet, horloge, stockage) = await Ouvrir();
        await carnet.NoterHumeur(2, causes: Causes.Sommeil);
        // Changer le niveau dans la foulée ne les perd pas.
        await carnet.NoterHumeur(3);
        Assert.Equal(Causes.Sommeil, Assert.Single(carnet.Humeurs).Causes);
        await carnet.NoterHumeur(3, causes: Causes.Amis | Causes.Meteo);
        var relu = await Rouvrir(stockage, horloge);
        Assert.Equal(Causes.Amis | Causes.Meteo, Assert.Single(relu.Humeurs).Causes);
        Assert.Contains("\"amis, meteo\"", (await stockage.LireTout()).Single(l => l.Genre == "humeur").Json, StringComparison.OrdinalIgnoreCase);

        await carnet.Supprimer(carnet.Humeurs[0]);
        Assert.DoesNotContain("meteo", carnet.Exporter(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Une_ancienne_humeur_se_lit_sans_cause()
    {
        var (carnet, horloge, stockage) = await Ouvrir();
        var profil = carnet.ProfilActif.Id;
        await stockage.Ecrire([new Ligne("humeur", "h", $$"""{"id":"h","profilId":"{{profil}}","le":"2026-06-10T09:00:00+00:00","niveau":4}""")]);
        Assert.Equal(Causes.Aucune, Assert.Single((await Rouvrir(stockage, horloge)).Humeurs).Causes);
    }

    [Fact]
    public void Le_poids_d_une_cause_compare_les_moments_racontes()
    {
        static Humeur H(int niveau, Causes causes) => new() { Niveau = niveau, Causes = causes };
        List<Humeur> humeurs =
        [
            H(1, Causes.Sommeil), H(2, Causes.Sommeil | Causes.Travail), H(2, Causes.Sommeil),
            H(4, Causes.Amis), H(5, Causes.Amis), H(4, Causes.Amis | Causes.Travail),
            H(1, Causes.Aucune), H(1, Causes.Aucune),
        ];
        var poids = PoidsDUneCause.De(humeurs);
        // Le travail n'est noté que deux fois : on n'en dit rien.
        Assert.Equal([Causes.Sommeil, Causes.Amis], poids.Select(p => p.Cause));
        Assert.Equal((3, 5.0 / 3, 13.0 / 3), (poids[0].Fois, poids[0].Avec, poids[0].Sans));
        Assert.Empty(PoidsDUneCause.De(humeurs.Take(3)));
    }

    [Fact]
    public async Task Le_journal_les_dit_et_les_cherche()
    {
        var (carnet, _, _) = await Ouvrir();
        await carnet.NoterHumeur(2, causes: Causes.Sante | Causes.Argent);
        Assert.Contains("(santé, argent)", carnet.EcrireLeJournal(DateOnly.MinValue, true));
        Assert.DoesNotContain("argent", carnet.EcrireLeJournal(DateOnly.MinValue, false));
        Assert.Single(Journal.Chercher(carnet.Journal, "sante"));
        Assert.Equal("Santé, argent", Mots.Noms(Causes.Argent | Causes.Sante));
        Assert.Equal("", Mots.Noms(Causes.Aucune));
    }
}

public class RecitTests
{
    private static List<JourDHumeur> Jours(DateOnly debut, params double?[] moyennes) => [.. moyennes.Select((m, i) => new JourDHumeur(debut.AddDays(i), m, m is null ? 0 : 1))];
    private static readonly DateOnly Debut = new(2026, 6, 1);
    private static DateOnly JourDe(DateTimeOffset instant) => DateOnly.FromDateTime(instant.DateTime);
    private static Activite Faite(string titre, int jour) => new() { Titre = titre, Etat = Etat.Faite, FinLe = new DateTimeOffset(Debut.AddDays(jour), new TimeOnly(12, 0), TimeSpan.Zero) };

    [Fact]
    public void Un_carnet_presque_vide_ne_raconte_rien() =>
        Assert.Empty(Recit.De(Jours(Debut, 3, null, null, null, 5), Jours(Debut.AddDays(-5), null, null, null, null, null), [Faite("a", 1)], JourDe));

    [Fact]
    public void La_periode_se_compare_a_celle_d_avant()
    {
        string Premiere(double maintenant, double avant) =>
            Recit.De(Jours(Debut, maintenant, maintenant, maintenant, maintenant, maintenant), Jours(Debut.AddDays(-5), avant, avant, avant, avant, avant), [], JourDe)[0];
        Assert.Equal("Ton humeur est plus haute que les 5 jours d'avant : 3,5 contre 2,5.", Premiere(3.5, 2.5));
        Assert.Equal("Ton humeur est plus basse que les 5 jours d'avant : 2,5 contre 3,5.", Premiere(2.5, 3.5));
        Assert.Equal("Ton humeur ressemble à celle des 5 jours d'avant.", Premiere(3.1, 3));
    }

    [Fact]
    public void Le_plus_beau_jour_les_habitudes_et_les_premieres_fois()
    {
        var phrases = Recit.De(Jours(Debut, 3, 4.5, 3, 3, 3), Jours(Debut.AddDays(-5), null, null, null, null, null),
            [Faite("Marcher", -3), Faite("marcher ", 0), Faite("Marcher", 1), Faite("Escalade", 1), Faite("Tir à l'arc", 3)], JourDe);
        Assert.Equal(
        [
            "Ton plus beau jour : mardi 2 juin, avec « Marcher » et « Escalade ».",
            "Ce que tu as fait le plus souvent : « Marcher », 2 fois.",
            "Pour la première fois : « Escalade » et « Tir à l'arc ».",
        ], phrases);
    }

    [Fact]
    public async Task Le_bilan_le_porte()
    {
        var (carnet, _, _) = await Ouvrir();
        for (var i = 1; i <= 2; i++) await carnet.AjouterLibre("Marcher", Categorie.Bouger, carnet.Aujourdhui.AddDays(-i), true, null);
        Assert.Equal("Ce que tu as fait le plus souvent : « Marcher », 2 fois.", Assert.Single(carnet.FaireLeBilan(14).Recit));
    }
}

public class PremierPasTests
{
    [Fact]
    public async Task Il_se_garde_et_se_coupe()
    {
        var (carnet, _, _) = await Ouvrir();
        var envie = await carnet.Enregistrer(new Envie { Titre = "Yoga", PremierPas = $"  dérouler le tapis{new string('.', 200)}" });
        Assert.StartsWith("dérouler", envie.PremierPas);
        Assert.Equal(120, envie.PremierPas.Length);
        await carnet.Supprimer(envie);
        Assert.DoesNotContain("tapis", carnet.Exporter());
    }

    [Fact]
    public void Il_compte_quand_l_elan_manque_et_seulement_la()
    {
        Suggestion Noter(string pas, int humeur) => Moteur.Proposer([Envie("a", effort: 2) with { PremierPas = pas }], [],
            new Contexte { Maintenant = Midi, Humeur = humeur, Energie = 2 }).Suggestions[0];
        Assert.Contains("tu sais par quoi commencer", Noter("sortir", 2).Raisons);
        Assert.True(Noter("sortir", 2).Score > Noter("", 2).Score);
        Assert.Equal(Noter("", 4).Score, Noter("sortir", 4).Score);
    }
}

public class NouveautesTests
{
    private const string Fichier = "# Nouveautés\r\n\r\n## 2.0.1\r\n\r\n- Petit.\r\n\r\n## 2.0.0\r\n\r\n- **Deux** : c'est bien. Et **gras**.\r\n- Corrigé : le reste.\r\n- **Fini.** Encore.\r\n\r\n## 1.0.0\r\n\r\n- **Un** : début.\r\n";

    [Fact]
    public void La_section_se_lit_point_par_point()
    {
        Assert.Equal([new("", "Petit."), new("Deux", "C'est bien. Et gras."), new("", "Corrigé : le reste."), new("Fini", "Encore.")], Nouveautes.Lire(Fichier, "2.0"));
        Assert.Single(Nouveautes.Lire(Fichier, "1.0"));
        Assert.Empty(Nouveautes.Lire(Fichier, "3.0"));
    }

    [Fact]
    public void La_version_en_cours_a_sa_section() => Assert.NotEmpty(Nouveautes.CetteVersion);

    [Fact]
    public async Task Une_simple_correction_ne_s_annonce_pas()
    {
        var (carnet, horloge, stockage) = await Ouvrir();
        async Task<bool> Venant(string version)
        {
            await stockage.Ecrire([new Ligne("reglages", "local", JsonSerializer.Serialize(new { profilActif = carnet.ProfilActif.Id, versionVue = version }))]);
            return (await Rouvrir(stockage, horloge)).NouveautesAMontrer;
        }
        Assert.False(await Venant(Nouveautes.Serie(Nouveautes.Version) + ".99"));
        Assert.True(await Venant("1.4.0"));
    }

    [Fact]
    public async Task Elles_se_montrent_une_fois_a_qui_vient_d_une_version_d_avant()
    {
        var (neuf, horloge, stockage) = await Ouvrir();
        Assert.False(neuf.NouveautesAMontrer);
        Assert.False((await Rouvrir(stockage, horloge)).NouveautesAMontrer);

        // Les réglages d'une version qui ne connaissait pas ce champ.
        await stockage.Ecrire([new Ligne("reglages", "local", JsonSerializer.Serialize(new { profilActif = neuf.ProfilActif.Id }))]);
        var ancien = await Rouvrir(stockage, horloge);
        Assert.True(ancien.NouveautesAMontrer);
        await ancien.NouveautesVues();
        await ancien.ToutEffacer();
        Assert.False((await Rouvrir(stockage, horloge)).NouveautesAMontrer);
    }
}
