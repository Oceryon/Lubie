using Thymos.Coeur;
using static Thymos.Tests.Fabrique;

namespace Thymos.Tests;

public class MoteurTests
{
    private static readonly Contexte Ici = new() { Maintenant = Midi, Humeur = 3, Energie = 2, Minutes = 60 };

    private static List<string> Titres(IEnumerable<Envie> envies, Contexte contexte, params Activite[] activites) =>
        [.. Moteur.Proposer(envies, activites, contexte).Suggestions.Select(s => s.Envie.Titre)];

    [Fact]
    public void Propose_trois_idees_au_plus()
    {
        var p = Moteur.Proposer(Enumerable.Range(1, 9).Select(i => Envie($"e{i}")), [], Ici);
        Assert.Equal(3, p.Suggestions.Count);
        Assert.True(p.ResteDesIdees);
    }

    [Fact]
    public void Ecarte_ce_qui_ne_tient_pas_dans_le_temps_et_le_dit()
    {
        var p = Moteur.Proposer([Envie("longue", minutes: 120)], [], Ici);
        Assert.Empty(p.Suggestions);
        Assert.Equal(1, p.Ecartees[Obstacle.Duree]);
    }

    [Fact]
    public void A_plat_rien_de_soutenu()
    {
        Assert.Equal(["douce"], Titres([Envie("douce", effort: 1), Envie("dure", effort: 3)], Ici with { Energie = 1 }));
    }

    [Theory]
    [InlineData(Lieu.Dehors, 2)]
    [InlineData(Lieu.Maison, 1)]
    [InlineData(Lieu.PeuImporte, 2)]
    public void Le_lieu_filtre_sans_ecarter_ce_qui_va_partout(Lieu lieu, int attendu)
    {
        Envie[] envies = [Envie("partout"), Envie("dehors") with { Lieu = Lieu.Dehors }];
        Assert.Equal(attendu, Titres(envies, Ici with { Lieu = lieu }).Count);
    }

    [Fact]
    public void Compagnie_et_budget_filtrent()
    {
        Envie[] envies = [Envie("solo") with { Compagnie = Compagnie.Seul }, Envie("payante") with { Cout = Cout.Petit }];
        Assert.Equal(["payante"], Titres(envies, Ici with { Compagnie = Compagnie.Accompagne }));
        Assert.Equal(["solo"], Titres(envies, Ici with { GratuitSeulement = true }));
    }

    [Fact]
    public void Ne_repropose_ni_le_prevu_ni_l_en_cours_ni_le_reporte_ni_le_realise()
    {
        Envie[] envies =
        [
            Envie("prevue"), Envie("encours"), Envie("libre"),
            Envie("reportee") with { ReporteeJusquA = Midi.AddHours(1) },
            Envie("realisee") with { Realisee = true },
        ];
        Activite[] activites = [new() { EnvieId = "prevue", Etat = Etat.Prevue }, new() { EnvieId = "encours", Etat = Etat.EnCours }];
        Assert.Equal(["libre"], Titres(envies, Ici, activites));
    }

    [Fact]
    public void Ce_qui_a_fait_du_bien_passe_devant_et_la_raison_s_affiche()
    {
        Envie[] envies = [Envie("neutre"), Envie("bonne")];
        Activite[] activites = [.. new[] { 10, 20, 30 }.SelectMany(j => new[] { Faite("bonne", 2, 4, j), Faite("neutre", 3, 3, j) })];
        var premiere = Moteur.Proposer(envies, activites, Ici).Suggestions[0];
        Assert.Equal("bonne", premiere.Envie.Titre);
        Assert.Contains("ton humeur est montée 3 fois sur 3", premiere.Raisons);
    }

    [Fact]
    public void Deux_bonnes_fois_ne_suffisent_pas_pour_l_affirmer()
    {
        var s = Moteur.Proposer([Envie("bonne")], [Faite("bonne", 2, 4), Faite("bonne", 2, 4)], Ici).Suggestions[0];
        Assert.DoesNotContain(s.Raisons, r => r.Contains("humeur"));
    }

    [Fact]
    public void Ce_qui_fait_baisser_l_humeur_recule()
    {
        Envie[] envies = [Envie("pesante"), Envie("autre")];
        Activite[] activites = [Faite("pesante", 4, 2), Faite("pesante", 4, 2), Faite("pesante", 4, 2)];
        Assert.Equal("autre", Titres(envies, Ici, activites)[0]);
    }

    [Fact]
    public void Une_envie_qui_dort_remonte()
    {
        Envie[] envies = [Envie("fraiche"), Envie("ancienne") with { CreeLe = Midi.AddDays(-45) }];
        var premiere = Moteur.Proposer(envies, [], Ici).Suggestions[0];
        Assert.Equal("ancienne", premiere.Envie.Titre);
        Assert.Contains("elle attend depuis 6 semaines", premiere.Raisons);
    }

    [Fact]
    public void Ce_qui_vient_d_etre_fait_attend_son_tour()
    {
        Assert.Equal("autre", Titres([Envie("hier"), Envie("autre")], Ici, Faite("hier", 3, 3, 0.5))[0]);
    }

    [Fact]
    public void Quand_ca_ne_va_pas_le_facile_est_signale()
    {
        var bas = Ici with { Humeur = 2 };
        Assert.Contains("facile à lancer", Moteur.Proposer([Envie("e", effort: 1)], [], bas).Suggestions[0].Raisons);
        Assert.Empty(Moteur.Proposer([Envie("e", effort: 1)], [], Ici).Suggestions[0].Raisons);
    }

    [Fact]
    public void Varie_les_genres()
    {
        Envie[] envies =
        [
            Envie("b1") with { Ardeur = 3 }, Envie("b2") with { Ardeur = 3 }, Envie("b3") with { Ardeur = 3 },
            Envie("calme", categorie: Categorie.SeReposer) with { Ardeur = 3 },
        ];
        Assert.Contains("calme", Titres(envies, Ici));
    }

    [Fact]
    public void Autres_idees_ne_remontre_pas_les_memes()
    {
        var envies = Enumerable.Range(1, 6).Select(i => Envie($"e{i}")).ToList();
        var avant = Titres(envies, Ici);
        var apres = Titres(envies, Ici with { DejaVues = avant.ToHashSet() });
        Assert.Equal(3, apres.Count);
        Assert.Empty(avant.Intersect(apres));
    }

    [Fact]
    public void Stable_dans_la_journee()
    {
        var envies = Enumerable.Range(1, 9).Select(i => Envie($"e{i}")).ToList();
        Assert.Equal(Titres(envies, Ici), Titres(envies, Ici with { Maintenant = Midi.AddHours(5) }));
    }
}
