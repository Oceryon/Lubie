using Lubie.Coeur;
using static Lubie.Tests.Fabrique;

namespace Lubie.Tests;

public class RythmeTests
{
    private static readonly Contexte Ici = new() { Maintenant = Midi, Humeur = 3 };

    private static Suggestion Premiere(double joursAvant) =>
        Moteur.Proposer([Envie("nager") with { Rythme = 7 }, Envie("autre")], [Faite("nager", 3, 3, joursAvant)], Ici).Suggestions[0];

    [Fact]
    public void Son_tour_revient_quand_le_rythme_est_atteint()
    {
        var s = Premiere(8);
        Assert.Equal("nager", s.Envie.Titre);
        Assert.Contains("c'est son tour", s.Raisons);
    }

    [Fact]
    public void Trop_tot_elle_laisse_la_place()
    {
        Assert.Equal("autre", Premiere(3).Envie.Titre);
    }

    [Fact]
    public void Jamais_faite_elle_n_a_pas_de_tour()
    {
        var s = Moteur.Proposer([Envie("nager") with { Rythme = 7, CreeLe = Midi.AddDays(-9) }], [], Ici).Suggestions[0];
        Assert.DoesNotContain("c'est son tour", s.Raisons);
    }

    [Fact]
    public async Task Le_rythme_se_garde()
    {
        var (carnet, horloge, stockage) = await Ouvrir();
        await carnet.Enregistrer(new Envie { Titre = "nager", Rythme = 14 });
        Assert.Equal(14, (await Rouvrir(stockage, horloge)).Envies[0].Rythme);
    }
}

public class BonsMomentsTests
{
    private static async Task<Carnet> AvecDesMoments(int combien)
    {
        var (carnet, _, _) = await Ouvrir();
        for (var i = 0; i < combien; i++)
            await carnet.RangerHumeur(new Humeur { Niveau = 5, Note = $"beau moment {i}" }, carnet.Aujourdhui.AddDays(-10 - i), new TimeOnly(9, 0));
        // Rien de tout cela n'est un bon moment à rappeler : sans mots, trop bas, trop récent.
        await carnet.RangerHumeur(new Humeur { Niveau = 5 }, carnet.Aujourdhui.AddDays(-20), new TimeOnly(9, 0));
        await carnet.RangerHumeur(new Humeur { Niveau = 2, Note = "dur" }, carnet.Aujourdhui.AddDays(-21), new TimeOnly(9, 0));
        await carnet.RangerHumeur(new Humeur { Niveau = 5, Note = "hier" }, carnet.Aujourdhui.AddDays(-1), new TimeOnly(14, 0));
        return carnet;
    }

    [Fact]
    public async Task Il_en_faut_trois_pour_en_rappeler_un()
    {
        Assert.Null((await AvecDesMoments(2)).BonMoment());
        Assert.StartsWith("beau moment", (await AvecDesMoments(3)).BonMoment()!.Humeur!.Note);
    }

    [Fact]
    public async Task Un_autre_en_montre_un_autre_puis_revient()
    {
        var carnet = await AvecDesMoments(3);
        var tour = Enumerable.Range(0, 3).Select(i => carnet.BonMoment(i)!.Humeur!.Note).ToList();
        Assert.Equal(3, tour.Distinct().Count());
        Assert.Equal(tour[0], carnet.BonMoment(3)!.Humeur!.Note);
        Assert.Equal(tour[0], carnet.BonMoment()!.Humeur!.Note);
    }

    [Fact]
    public async Task On_peut_ne_pas_en_vouloir()
    {
        var carnet = await AvecDesMoments(3);
        await carnet.MontrerLesBonsMoments(false);
        Assert.Null(carnet.BonMoment());
    }

    [Fact]
    public async Task Une_activite_qui_a_fait_du_bien_compte_meme_sans_mots()
    {
        var jours = Journal.De([], [Faite("a", 2, 4), Faite("b", 3, 5), Faite("c", 1, 4), Faite("d", 4, 4), Faite("e", 1, 3)], i => DateOnly.FromDateTime(i.DateTime));
        var tour = Enumerable.Range(0, 3).Select(i => Journal.BonMoment(jours, Midi, i)!.Activite!.Titre).Order();
        Assert.Equal(["a", "b", "c"], tour);
        await Task.CompletedTask;
    }
}

public class JournalChercheTests
{
    [Fact]
    public async Task La_recherche_ne_garde_que_les_moments_qui_en_parlent()
    {
        var (carnet, _, _) = await Ouvrir();
        await carnet.AjouterLibre("Marche en forêt", Categorie.Bouger, carnet.Aujourdhui.AddDays(-3), true, 4);
        await carnet.RangerHumeur(new Humeur { Niveau = 4, Note = "Dîner avec Zoé" }, carnet.Aujourdhui.AddDays(-3), new TimeOnly(20, 0));
        await carnet.NoterHumeur(3);
        var trouve = Assert.Single(Journal.Chercher(carnet.Journal, "foret"));
        Assert.Equal("Marche en forêt", Assert.Single(trouve.Entrees).Activite!.Titre);
        Assert.Single(Journal.Chercher(carnet.Journal, "zoe diner"));
        Assert.Empty(Journal.Chercher(carnet.Journal, "plage"));
        Assert.Equal(4.0, Journal.Moyenne(carnet.Journal[1]));
    }
}

public class CarnetPrepareTests
{
    [Fact]
    public async Task Les_listes_suivent_chaque_changement()
    {
        var (carnet, _, _) = await Ouvrir();
        Assert.Empty(carnet.Envies);
        Assert.Empty(carnet.Journal);
        var envie = await carnet.Enregistrer(new Envie { Titre = "a" });
        Assert.Same(carnet.Envies, carnet.Envies);
        Assert.Single(carnet.Envies);
        await carnet.NoterHumeur(4);
        Assert.Single(carnet.Journal);
        var annuler = await carnet.Supprimer(envie);
        Assert.Empty(carnet.Envies);
        await annuler();
        Assert.Single(carnet.Envies);
        await carnet.ChangerDeProfil(await carnet.AjouterProfil("Zoé"));
        Assert.Empty(carnet.Envies);
        Assert.Empty(carnet.Humeurs);
        await carnet.ToutEffacer();
        Assert.Empty(carnet.Journal);
    }

    [Fact]
    public async Task Une_activite_prevue_se_corrige()
    {
        var (carnet, _, _) = await Ouvrir();
        var a = await carnet.AjouterLibre("Pisine", Categorie.Decouvrir, carnet.Aujourdhui, false, null);
        await carnet.Modifier(a with { Titre = "Piscine", Note = "prendre le bonnet", PrevueLe = carnet.Aujourdhui.AddDays(1) });
        var lue = Assert.Single(carnet.Activites);
        Assert.Equal(("Piscine", "prendre le bonnet", Etat.Prevue), (lue.Titre, lue.Note, lue.Etat));
        await Assert.ThrowsAsync<ArgumentException>(() => carnet.Modifier(a with { Titre = " " }));
    }

    [Fact]
    public async Task Une_sauvegarde_protegee_se_reconnait_et_ne_se_reprend_pas_telle_quelle()
    {
        var (carnet, _, _) = await Ouvrir();
        const string protegee = """{"format":"lubie-protegee","version":1,"donnees":"abc"}""";
        Assert.True(Carnet.EstProtegee(protegee));
        Assert.False(Carnet.EstProtegee(carnet.Exporter()));
        Assert.All(["", "[]", "{}", """{"format":3}""", "bonjour"], t => Assert.False(Carnet.EstProtegee(t)));
        await Assert.ThrowsAsync<SauvegardeIllisible>(() => carnet.Importer(protegee));
    }
}
