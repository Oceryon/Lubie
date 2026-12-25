using Thymos.Coeur;
using static Thymos.Tests.Fabrique;

namespace Thymos.Tests;

public class JournalTests
{
    private static readonly TimeOnly DixHeures = new(10, 0);

    [Fact]
    public async Task Le_journal_garde_les_mots_et_range_le_ressenti_avec_son_activite()
    {
        var (carnet, horloge, _) = await Ouvrir();
        await carnet.NoterHumeur(2, 1, "mal dormi");
        horloge.Avancer(24);
        var activite = await carnet.Commencer(await carnet.Enregistrer(new Envie { Titre = "Marcher" }));
        horloge.Avancer(1);
        await carnet.Terminer(activite, 4, "au soleil");

        var jours = carnet.Journal;
        Assert.Equal([new DateOnly(2026, 6, 11), new DateOnly(2026, 6, 10)], jours.Select(j => j.Jour));
        Assert.Equal("au soleil", Assert.Single(jours[0].Entrees).Activite!.Note);
        Assert.Equal("mal dormi", Assert.Single(jours[1].Entrees).Humeur!.Note);
    }

    [Fact]
    public async Task Une_humeur_se_corrige_longtemps_apres()
    {
        var (carnet, horloge, _) = await Ouvrir();
        horloge.Avancer(0.01);
        var humeur = await carnet.NoterHumeur(2, 1, "mal dormi");
        horloge.Avancer(48);
        await carnet.RangerHumeur(humeur with { Niveau = 3, Note = "bien dormi" }, carnet.JourDe(humeur.Le), TimeOnly.FromDateTime(carnet.HeureLocale(humeur.Le)));
        var corrigee = Assert.Single(carnet.Humeurs);
        Assert.Equal((3, "bien dormi", humeur.Le), (corrigee.Niveau, corrigee.Note, corrigee.Le));
        Assert.True(corrigee.ModifieLe > humeur.ModifieLe);
    }

    [Fact]
    public async Task Une_humeur_s_ajoute_apres_coup_mais_pas_dans_le_futur()
    {
        var (carnet, _, _) = await Ouvrir();
        await carnet.RangerHumeur(new Humeur { Niveau = 5 }, carnet.Aujourdhui.AddDays(-2), DixHeures);
        await carnet.RangerHumeur(new Humeur { Niveau = 1 }, carnet.Aujourdhui.AddDays(3), DixHeures);
        Assert.Equal([new DateTime(2026, 6, 8, 10, 0, 0), new DateTime(2026, 6, 10, 12, 0, 0)], carnet.Humeurs.Select(h => carnet.HeureLocale(h.Le)));
        Assert.All(carnet.Humeurs, h => Assert.Equal(carnet.ProfilActif.Id, h.ProfilId));
    }

    [Fact]
    public async Task Corriger_une_activite_accorde_l_humeur_relevee_a_la_fin()
    {
        var (carnet, horloge, _) = await Ouvrir();
        var activite = await carnet.Commencer(await carnet.Enregistrer(new Envie { Titre = "Marcher" }));
        horloge.Avancer(1);
        await carnet.Terminer(activite, 2);

        await carnet.Corriger(carnet.Activites[0] with { HumeurApres = 4, Note = "finalement bien" }, carnet.Aujourdhui.AddDays(-1));
        var faite = Assert.Single(carnet.Activites);
        Assert.Equal(new DateTime(2026, 6, 9, 13, 0, 0), carnet.HeureLocale(faite.FinLe!.Value));
        Assert.Equal(TimeSpan.FromHours(1), faite.FinLe - faite.DebutLe);
        Assert.Equal((4, faite.FinLe.Value), (Assert.Single(carnet.Humeurs).Niveau, carnet.Humeurs[0].Le));

        await carnet.Corriger(faite with { HumeurApres = null }, carnet.Aujourdhui.AddDays(-1));
        Assert.Empty(carnet.Humeurs);
        await Assert.ThrowsAsync<ArgumentException>(() => carnet.Corriger(faite with { Titre = " " }, carnet.Aujourdhui));
    }

    [Fact]
    public async Task Une_activite_ajoutee_apres_coup_compte_comme_un_releve_sans_pretendre_a_une_heure()
    {
        var (carnet, horloge, _) = await Ouvrir();
        horloge.Avancer(2);
        var hier = await carnet.AjouterLibre("Cinéma", Categorie.Decouvrir, carnet.Aujourdhui.AddDays(-1), true, 4);
        var tantot = await carnet.AjouterLibre("Sieste", Categorie.SeReposer, carnet.Aujourdhui, true, null);
        Assert.Equal(hier.Id, Assert.Single(carnet.Humeurs).ActiviteId);
        Assert.False(carnet.HeureConnue(hier));
        Assert.True(carnet.HeureConnue(tantot));
    }

    [Fact]
    public async Task Deux_activites_en_cours_se_voient_toutes_les_deux()
    {
        var (carnet, horloge, _) = await Ouvrir();
        await carnet.Commencer(await carnet.Enregistrer(new Envie { Titre = "Lessive" }));
        horloge.Avancer(0.5);
        await carnet.Commencer(await carnet.Enregistrer(new Envie { Titre = "Lire" }));
        Assert.Equal(["Lire", "Lessive"], carnet.EnCours.Select(a => a.Titre));
    }

    [Fact]
    public async Task Commencer_et_terminer_s_annulent()
    {
        var (carnet, _, _) = await Ouvrir();
        var envie = await carnet.Enregistrer(new Envie { Titre = "Voir la mer", Renouvelable = false });
        var prevue = await carnet.Planifier(envie, carnet.Aujourdhui);
        var annulerDebut = await carnet.Demarrer(prevue);
        Assert.Single(carnet.EnCours);
        await annulerDebut();
        Assert.Equal((Etat.Prevue, prevue.PrevueLe), (carnet.Activites[0].Etat, carnet.Activites[0].PrevueLe));

        await carnet.Demarrer(carnet.Activites[0]);
        var annulerFin = await carnet.Terminer(carnet.EnCours[0], 5, "superbe");
        Assert.True(carnet.Envie(envie.Id)!.Realisee);
        await annulerFin();
        Assert.False(carnet.Envie(envie.Id)!.Realisee);
        Assert.Equal((Etat.EnCours, ""), (carnet.Activites[0].Etat, carnet.Activites[0].Note));
        Assert.Empty(carnet.Humeurs);
    }

    [Fact]
    public async Task La_sauvegarde_se_rappelle_apres_un_mois_et_vingt_fiches()
    {
        var (carnet, horloge, stockage) = await Ouvrir();
        horloge.Avancer(24 * 40);
        Assert.False(carnet.SauvegardeConseillee);
        async Task Remplir(int fiches) { for (var i = 0; i < fiches; i++) { horloge.Avancer(1); await carnet.NoterHumeur(3); } }

        await Remplir(25);
        Assert.False(carnet.SauvegardeConseillee);
        horloge.Avancer(24 * 30);
        Assert.True(carnet.SauvegardeConseillee);

        await carnet.ReporterLeRappel();
        Assert.False(carnet.SauvegardeConseillee);
        horloge.Avancer(24 * 30);
        Assert.True((await Rouvrir(stockage, horloge)).SauvegardeConseillee);

        await carnet.NoterLaSauvegarde();
        await Remplir(5);
        horloge.Avancer(24 * 40);
        Assert.False(carnet.SauvegardeConseillee);
        await Remplir(15);
        Assert.True(carnet.SauvegardeConseillee);
    }

    [Fact]
    public async Task Un_appareil_rempli_par_une_sauvegarde_en_retient_la_date()
    {
        var (ancien, _, _) = await Ouvrir();
        await ancien.NoterHumeur(3);
        var json = ancien.Exporter();
        var (nouveau, _, _) = await Ouvrir();
        await nouveau.Importer(json);
        Assert.Equal(Midi, nouveau.Reglages.DerniereSauvegardeLe);

        var (occupe, _, _) = await Ouvrir();
        await occupe.NoterHumeur(1);
        await occupe.Importer(json);
        Assert.Null(occupe.Reglages.DerniereSauvegardeLe);
    }
}
