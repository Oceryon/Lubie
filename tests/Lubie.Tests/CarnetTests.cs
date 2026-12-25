using Lubie.Coeur;
using static Lubie.Tests.Fabrique;

namespace Lubie.Tests;

public class CarnetTests
{
    [Fact]
    public async Task Un_carnet_neuf_a_un_profil_et_rien_d_autre()
    {
        var (carnet, _, _) = await Ouvrir();
        Assert.Equal("Moi", carnet.ProfilActif.Nom);
        Assert.Empty(carnet.Envies);
    }

    [Fact]
    public async Task Deux_ecrans_qui_ouvrent_en_meme_temps_partagent_le_meme_profil()
    {
        var stockage = new StockageEnMemoire();
        var carnet = new Carnet(stockage, new Horloge(Midi));
        await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(carnet.Ouvrir)));
        Assert.Single(await stockage.LireTout(), l => l.Genre == "profil");
    }

    [Fact]
    public async Task Tout_se_retrouve_apres_fermeture()
    {
        var (carnet, horloge, stockage) = await Ouvrir();
        await carnet.NoterHumeur(2, 1, "fatigué");
        var envie = await carnet.Enregistrer(new Envie { Titre = "  Marcher  ", Lieu = Lieu.Dehors });
        await carnet.Planifier(envie, carnet.Aujourdhui);
        await carnet.ChangerDeTheme(Theme.Sombre);

        var relu = await Rouvrir(stockage, horloge);
        Assert.Equal("Marcher", Assert.Single(relu.Envies).Titre);
        Assert.Equal(Lieu.Dehors, relu.Envies[0].Lieu);
        Assert.Equal((2, 1, "fatigué"), (relu.Humeurs[0].Niveau, relu.Humeurs[0].Energie, relu.Humeurs[0].Note));
        Assert.Equal(new DateOnly(2026, 6, 10), Assert.Single(relu.Activites).PrevueLe);
        Assert.Equal(Theme.Sombre, relu.Reglages.Theme);
        Assert.Equal(carnet.ProfilActif, relu.ProfilActif);
    }

    [Fact]
    public async Task Deux_touches_rapprochees_corrigent_la_meme_humeur()
    {
        var (carnet, horloge, _) = await Ouvrir();
        await carnet.NoterHumeur(2);
        await carnet.NoterHumeur(4, 3);
        Assert.Equal(4, Assert.Single(carnet.Humeurs).Niveau);
        horloge.Avancer(1);
        await carnet.NoterHumeur(3);
        Assert.Equal(2, carnet.Humeurs.Count);
    }

    [Fact]
    public async Task Un_appui_sur_l_ecran_d_accueil_se_defait()
    {
        var (carnet, horloge, stockage) = await Ouvrir();
        await (await carnet.NoterDUnAppui(1))();
        Assert.Empty(carnet.Humeurs);

        await carnet.NoterHumeur(4, 3, "bien dormi");
        await (await carnet.NoterDUnAppui(1))();
        Assert.Equal((4, 3, "bien dormi"), (carnet.Humeurs[0].Niveau, carnet.Humeurs[0].Energie, carnet.Humeurs[0].Note));

        horloge.Avancer(5);
        await (await carnet.NoterDUnAppui(1))();
        Assert.Equal(4, Assert.Single((await Rouvrir(stockage, horloge)).Humeurs).Niveau);
    }

    [Fact]
    public async Task Une_activite_garde_l_humeur_d_avant_et_d_apres()
    {
        var (carnet, horloge, _) = await Ouvrir();
        await carnet.NoterHumeur(2, 2);
        var envie = await carnet.Enregistrer(new Envie { Titre = "Marcher" });
        var activite = await carnet.Commencer(envie);
        Assert.Equal([activite], carnet.EnCours);
        horloge.Avancer(1);
        await carnet.Terminer(activite, 4, "au soleil");

        var faite = Assert.Single(carnet.Activites);
        Assert.Equal((Etat.Faite, 2, 4), (faite.Etat, faite.HumeurAvant, faite.HumeurApres));
        Assert.Empty(carnet.EnCours);
        Assert.Equal([2, 4], carnet.Humeurs.Select(h => h.Niveau));
    }

    [Fact]
    public async Task Une_humeur_trop_ancienne_ne_sert_pas_de_depart()
    {
        var (carnet, horloge, _) = await Ouvrir();
        await carnet.NoterHumeur(2);
        horloge.Avancer(4);
        Assert.Null((await carnet.Commencer(await carnet.Enregistrer(new Envie { Titre = "x" }))).HumeurAvant);
    }

    [Fact]
    public async Task Une_envie_d_une_seule_fois_quitte_la_reserve_et_y_revient_si_on_annule()
    {
        var (carnet, _, _) = await Ouvrir();
        var envie = await carnet.Enregistrer(new Envie { Titre = "Voir l'aurore boréale", Renouvelable = false });
        await carnet.Terminer(await carnet.Commencer(envie), 5);
        Assert.True(carnet.Envie(envie.Id)!.Realisee);

        var annuler = await carnet.Supprimer(carnet.Activites[0]);
        Assert.False(carnet.Envie(envie.Id)!.Realisee);
        Assert.Empty(carnet.Humeurs);

        await annuler();
        Assert.True(carnet.Envie(envie.Id)!.Realisee);
        Assert.Single(carnet.Activites);
        Assert.Single(carnet.Humeurs);
    }

    [Fact]
    public async Task Supprimer_efface_le_texte_du_stockage()
    {
        var (carnet, _, stockage) = await Ouvrir();
        await carnet.Supprimer(await carnet.Enregistrer(new Envie { Titre = "secret-titre", Note = "secret-note" }));
        Assert.Empty(carnet.Envies);
        Assert.DoesNotContain(await stockage.LireTout(), l => l.Json.Contains("secret"));
    }

    [Fact]
    public async Task Pas_aujourd_hui_dure_jusqu_a_minuit_heure_locale()
    {
        var (carnet, horloge, _) = await Ouvrir();
        await carnet.Reporter(await carnet.Enregistrer(new Envie { Titre = "x", Minutes = 30 }));
        Contexte Ici() => new() { Maintenant = carnet.Maintenant };
        horloge.Avancer(11.9);
        Assert.Empty(carnet.Proposer(Ici()).Suggestions);
        horloge.Avancer(0.2);
        Assert.Single(carnet.Proposer(Ici()).Suggestions);
    }

    [Fact]
    public async Task Piocher_ne_double_rien()
    {
        var (carnet, _, _) = await Ouvrir();
        await carnet.Enregistrer(new Envie { Titre = "lire un chapitre" });
        Assert.Equal(IdeesDeDepart.Toutes.Count - 1, (await carnet.Piocher(IdeesDeDepart.Toutes)).Count);
        Assert.Empty(await carnet.Piocher(IdeesDeDepart.Toutes));
    }

    [Fact]
    public async Task Une_activite_passee_reste_dans_son_jour()
    {
        var (carnet, _, _) = await Ouvrir();
        var hier = carnet.Aujourdhui.AddDays(-1);
        var a = await carnet.AjouterLibre("Cinéma", Categorie.Decouvrir, hier, true, 4);
        Assert.Equal(hier, carnet.JourDe(a.FinLe!.Value));
    }

    [Fact]
    public async Task Les_profils_sont_etanches()
    {
        var (carnet, _, _) = await Ouvrir();
        await carnet.Enregistrer(new Envie { Titre = "à moi" });
        var moi = carnet.ProfilActif;
        var autre = await carnet.AjouterProfil("Camille");
        await carnet.ChangerDeProfil(autre);
        Assert.Empty(carnet.Envies);
        await carnet.Enregistrer(new Envie { Titre = "à Camille" });
        await carnet.ChangerDeProfil(moi);
        Assert.Equal("à moi", Assert.Single(carnet.Envies).Titre);

        await carnet.SupprimerProfil(moi);
        Assert.Equal("Camille", carnet.ProfilActif.Nom);
        Assert.Equal("à Camille", Assert.Single(carnet.Envies).Titre);
        await Assert.ThrowsAsync<InvalidOperationException>(() => carnet.SupprimerProfil(autre));
    }

    [Fact]
    public async Task Une_sauvegarde_restaure_un_appareil_neuf()
    {
        var (carnet, _, _) = await Ouvrir();
        await carnet.NoterHumeur(4, 2);
        await carnet.Piocher(IdeesDeDepart.Toutes.Take(3));

        var (neuf, _, _) = await Ouvrir();
        await neuf.Importer(carnet.Exporter());
        Assert.Equal(carnet.ProfilActif.Id, neuf.ProfilActif.Id);
        Assert.Single(neuf.Profils);
        Assert.Equal(3, neuf.Envies.Count);
        Assert.Single(neuf.Humeurs);

        var bis = await neuf.Importer(carnet.Exporter());
        Assert.Equal((0, 0), (bis.Ajoutees, bis.MisesAJour));
    }

    [Fact]
    public async Task La_fusion_garde_le_plus_recent_et_respecte_les_suppressions()
    {
        var (a, horlogeA, _) = await Ouvrir();
        var gardee = await a.Enregistrer(new Envie { Titre = "gardée" });
        var jetee = await a.Enregistrer(new Envie { Titre = "jetée" });
        var (b, horlogeB, _) = await Ouvrir();
        await b.Importer(a.Exporter());

        horlogeA.Avancer(1);
        await a.Enregistrer(gardee with { Titre = "ancienne version" });
        await a.Supprimer(jetee);
        horlogeB.Avancer(2);
        await b.Enregistrer(gardee with { Titre = "version récente" });

        await b.Importer(a.Exporter());
        Assert.Equal("version récente", Assert.Single(b.Envies).Titre);
        await a.Importer(b.Exporter());
        Assert.Equal("version récente", Assert.Single(a.Envies).Titre);
    }

    [Theory]
    [InlineData("pas du json")]
    [InlineData("{}")]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("""{"format":"autre","version":1}""")]
    [InlineData("""{"format":"thymos","version":99}""")]
    public async Task Un_mauvais_fichier_est_refuse_sans_rien_toucher(string json)
    {
        var (carnet, _, _) = await Ouvrir();
        await carnet.Enregistrer(new Envie { Titre = "x" });
        await Assert.ThrowsAsync<SauvegardeIllisible>(() => carnet.Importer(json));
        Assert.Single(carnet.Envies);
    }

    [Fact]
    public async Task Une_sauvegarde_bricolee_est_ramenee_dans_les_clous()
    {
        var (carnet, _, _) = await Ouvrir();
        var id = carnet.ProfilActif.Id;
        await carnet.Importer($$"""
            {"format":"thymos","version":1,"profils":null,"activites":[null],
             "envies":[{"id":"e","profilId":"{{id}}","titre":null,"minutes":-5,"effort":99}],
             "humeurs":[{"id":"h","profilId":"{{id}}","niveau":42}]}
            """);
        Assert.Equal((5, 3), (carnet.Envies[0].Minutes, carnet.Envies[0].Effort));
        Assert.Equal(5, carnet.Humeurs[0].Niveau);
    }

    /// <summary>Un carnet écrit par une version plus ancienne n'a pas les champs ajoutés depuis.</summary>
    [Fact]
    public async Task Un_champ_absent_prend_sa_valeur_par_defaut()
    {
        var (carnet, _, _) = await Ouvrir();
        await carnet.Importer("""{"format":"thymos","version":1,"envies":[{"id":"e"}],"activites":[{"id":"a"}],"humeurs":[{"id":"h"}],"profils":[{"id":"p"}]}""");
        await carnet.ChangerDeProfil(carnet.Profils.Single(p => p.Id == "p"));
        var lue = System.Text.Json.JsonDocument.Parse(carnet.Exporter()).RootElement;
        void Comparer<T>(string genre, T neuve) where T : Fiche
        {
            var attendue = System.Text.Json.JsonSerializer.SerializeToElement(neuve, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)
                { Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } });
            var fiche = lue.GetProperty(genre).EnumerateArray().Single(f => f.GetProperty("id").GetString() == neuve.Id);
            Assert.All(attendue.EnumerateObject(), champ => Assert.Equal((champ.Name, champ.Value.ToString()), (champ.Name, fiche.GetProperty(champ.Name).ToString())));
        }
        Comparer("envies", new Envie { Id = "e" });
        Comparer("activites", new Activite { Id = "a" });
        Comparer("humeurs", new Humeur { Id = "h" });
        Comparer("profils", new Profil { Id = "p" });
    }

    [Fact]
    public async Task Une_ligne_abimee_n_empeche_pas_d_ouvrir()
    {
        var (carnet, horloge, stockage) = await Ouvrir();
        await carnet.Enregistrer(new Envie { Titre = "x" });
        await stockage.Ecrire([new Ligne("envie", "cassee", "{oups"), new Ligne("inconnu", "z", "{}")]);
        var relu = await Rouvrir(stockage, horloge);
        Assert.Single(relu.Envies);
        Assert.Equal(2, relu.LignesIllisibles);
    }

    [Fact]
    public async Task Tout_effacer_ne_laisse_rien()
    {
        var (carnet, _, stockage) = await Ouvrir();
        await carnet.Piocher(IdeesDeDepart.Toutes);
        await carnet.ToutEffacer();
        Assert.Empty(carnet.Envies);
        Assert.Equal(2, (await stockage.LireTout()).Count);
    }
}
