using Lubie.Coeur;
using static Lubie.Tests.Fabrique;

namespace Lubie.Tests;

public class DateLimiteEtMomentTests
{
    private static readonly Contexte Ici = new() { Maintenant = Midi, Humeur = 3 };
    private static readonly DateOnly Jour = new(2026, 6, 10);

    private static Propositions Proposer(Contexte contexte, params Envie[] envies) => Moteur.Proposer(envies, [], contexte);

    [Fact]
    public void Une_envie_qui_finit_bientot_passe_devant_et_le_dit()
    {
        var premiere = Proposer(Ici, Envie("libre"), Envie("expo") with { JusquAu = Jour.AddDays(3) }).Suggestions[0];
        Assert.Equal("expo", premiere.Envie.Titre);
        Assert.Contains("plus que 3 jours", premiere.Raisons);
    }

    [Fact]
    public void Une_date_lointaine_ne_presse_pas()
    {
        Assert.Empty(Proposer(Ici, Envie("expo") with { JusquAu = Jour.AddDays(15) }).Suggestions[0].Raisons);
    }

    [Fact]
    public void Le_dernier_jour_compte_encore_le_lendemain_non()
    {
        Assert.Contains("c'est le dernier jour", Proposer(Ici, Envie("expo") with { JusquAu = Jour }).Suggestions[0].Raisons);
        var apres = Proposer(Ici, Envie("expo") with { JusquAu = Jour.AddDays(-1) });
        Assert.Empty(apres.Suggestions);
        Assert.Equal(1, apres.Ecartees[Obstacle.Passee]);
    }

    [Theory]
    [InlineData(4, Creneau.Soir)]
    [InlineData(5, Creneau.Matin)]
    [InlineData(11, Creneau.Matin)]
    [InlineData(12, Creneau.ApresMidi)]
    [InlineData(18, Creneau.Soir)]
    public void Chaque_moment_a_ses_envies(int heure, Creneau attendu)
    {
        var alors = Ici with { Maintenant = new DateTimeOffset(2026, 6, 10, heure, 0, 0, TimeSpan.FromHours(2)) };
        var creneaux = Enum.GetValues<Creneau>().Select(c => Envie(c.ToString()) with { Creneau = c }).ToArray();
        var p = Proposer(alors, creneaux);
        Assert.Equal(new[] { nameof(Creneau.PeuImporte), attendu.ToString() }.Order(), p.Suggestions.Select(s => s.Envie.Titre).Order());
        Assert.Equal(2, p.Ecartees[Obstacle.Creneau]);
    }

    [Fact]
    public async Task Le_carnet_lit_le_moment_a_l_heure_locale()
    {
        var (carnet, horloge, _) = await Ouvrir();
        await carnet.Enregistrer(new Envie { Titre = "terrasse", Creneau = Creneau.Soir });
        // 16 h 30 en temps universel : déjà le soir à Paris.
        horloge.Instant = new DateTimeOffset(2026, 6, 10, 16, 30, 0, TimeSpan.Zero);
        Assert.Single(carnet.Proposer(new Contexte { Maintenant = carnet.Maintenant }).Suggestions);
    }

    [Fact]
    public void Une_envie_souvent_repoussee_laisse_la_place()
    {
        var p = Proposer(Ici, Envie("a") with { Reports = 4 }, Envie("b"));
        Assert.Equal(["b", "a"], p.Suggestions.Select(s => s.Envie.Titre));
    }

    [Fact]
    public async Task Les_reports_se_comptent_puis_s_oublient_quand_c_est_fait()
    {
        var (carnet, horloge, _) = await Ouvrir();
        var envie = await carnet.Enregistrer(new Envie { Titre = "Nager" });
        for (var i = 1; i <= 3; i++)
        {
            await carnet.Reporter(carnet.Envie(envie.Id)!);
            Assert.Equal(i, carnet.Envie(envie.Id)!.Reports);
            horloge.Avancer(24);
        }
        var annuler = await carnet.Terminer(await carnet.Commencer(carnet.Envie(envie.Id)!), 4);
        Assert.Equal((0, false), (carnet.Envie(envie.Id)!.Reports, carnet.Envie(envie.Id)!.Realisee));
        await annuler();
        Assert.Equal(3, carnet.Envie(envie.Id)!.Reports);
    }

    [Fact]
    public async Task La_date_limite_se_garde_et_ne_dort_plus_une_fois_passee()
    {
        var (carnet, horloge, stockage) = await Ouvrir();
        await carnet.Enregistrer(new Envie { Titre = "expo", JusquAu = Jour.AddDays(5), Creneau = Creneau.ApresMidi });
        horloge.Avancer(24 * 30);
        var relu = await Rouvrir(stockage, horloge);
        var envie = Assert.Single(relu.Envies);
        Assert.Equal((Jour.AddDays(5), Creneau.ApresMidi), (envie.JusquAu, envie.Creneau));
        Assert.True(relu.EstPassee(envie));
        Assert.Empty(relu.FaireLeBilan(30).Endormies);
    }
}

public class FinOublieeTests
{
    [Fact]
    public async Task Une_activite_oubliee_se_termine_quand_elle_a_du_finir()
    {
        var (carnet, horloge, _) = await Ouvrir();
        var activite = await carnet.Commencer(await carnet.Enregistrer(new Envie { Titre = "Marcher", Minutes = 60 }));
        horloge.Avancer(2.5);
        Assert.Null(carnet.FinProbable(activite));
        horloge.Avancer(20);
        var fin = carnet.FinProbable(activite);
        Assert.Equal(Midi.AddHours(1), fin);
        await carnet.Terminer(activite, 4, "", fin);
        var faite = Assert.Single(carnet.Activites);
        Assert.Equal((fin, true), (faite.FinLe, faite.FinEstimee));
        Assert.Equal(Midi.AddHours(1), Assert.Single(carnet.Humeurs).Le);
    }

    [Fact]
    public async Task Une_activite_prevue_hier_se_note_hier_sans_heure()
    {
        var (carnet, horloge, _) = await Ouvrir();
        var activite = await carnet.AjouterLibre("Vélo", Categorie.Bouger, carnet.Aujourdhui, faite: false, null);
        Assert.Null(carnet.FinProbable(activite));
        horloge.Avancer(24);
        await carnet.Terminer(activite, 5, "", carnet.FinProbable(activite));
        var faite = Assert.Single(carnet.Activites);
        Assert.Equal(new DateOnly(2026, 6, 10), carnet.JourDe(faite.FinLe!.Value));
        Assert.False(carnet.HeureConnue(faite));
    }
}

public class PasseTests
{
    private static Activite Duree(double minutes, bool estimee = false) => new()
    {
        Etat = Etat.Faite, DebutLe = Midi, FinLe = Midi.AddMinutes(minutes), FinEstimee = estimee,
    };

    [Fact]
    public void La_duree_habituelle_est_la_mediane_des_fois_mesurees()
    {
        var p = Passe.De([Duree(40), Duree(47), Duree(300), Duree(1), Duree(900), Duree(60, estimee: true)]);
        Assert.Equal((6, 45, 60), (p.Fois, p.Minutes, p.DureeAPrevoir));
    }

    [Fact]
    public void Deux_mesures_ne_font_pas_une_habitude()
    {
        Assert.Null(Passe.De([Duree(40), Duree(47)]).Minutes);
        Assert.Null(Passe.De([]).Derniere);
    }

    [Theory]
    [InlineData(65, 60)]
    [InlineData(75, 120)]
    [InlineData(700, 480)]
    public void La_duree_a_prevoir_laisse_un_peu_de_marge(int minutes, int attendu)
    {
        Assert.Equal(attendu, Passe.De([Duree(minutes), Duree(minutes), Duree(minutes)]).DureeAPrevoir);
    }

    [Fact]
    public async Task Une_activite_libre_devient_une_envie_avec_son_passe()
    {
        var (carnet, _, _) = await Ouvrir();
        var jour = carnet.Aujourdhui;
        await carnet.AjouterLibre("Piscine", Categorie.Bouger, jour.AddDays(-9), true, 4);
        var derniere = await carnet.AjouterLibre("piscine", Categorie.Bouger, jour.AddDays(-2), true, 5);
        var annuler = await carnet.EnFaireUneEnvie(derniere);
        var envie = Assert.Single(carnet.Envies);
        Assert.Equal((Categorie.Bouger, 2), (envie.Categorie, carnet.PasseDe(envie).Fois));
        await annuler();
        Assert.Empty(carnet.Envies);
        Assert.All(carnet.Activites, a => Assert.Null(a.EnvieId));
    }

    [Fact]
    public async Task Elle_rejoint_l_envie_du_meme_nom_s_il_y_en_a_une()
    {
        var (carnet, _, _) = await Ouvrir();
        var envie = await carnet.Enregistrer(new Envie { Titre = "Théâtre", Realisee = true });
        await carnet.EnFaireUneEnvie(await carnet.AjouterLibre("theatre", Categorie.Decouvrir, carnet.Aujourdhui, true, null));
        Assert.Equal((envie.Id, false), (Assert.Single(carnet.Envies).Id, carnet.Envies[0].Realisee));
        Assert.Equal(1, carnet.PasseDe(envie).Fois);
    }
}

public class ListeEtDoublonsTests
{
    [Fact]
    public void Une_liste_collee_donne_une_envie_par_ligne()
    {
        var liste = Textes.Liste("- Aller nager\r\n* Lire Proust\n\n3. Voir la mer\n[ ] Coudre\n- [x] Déjà fait\n✅ Fait aussi\n• aller  NAGER\n2001, l'odyssée de l'espace\nVoir https://exemple.fr/a");
        Assert.Equal(["Aller nager", "Lire Proust", "Voir la mer", "Coudre", "2001, l'odyssée de l'espace", "Voir"], liste.Select(e => e.Titre));
        Assert.Equal("Voir https://exemple.fr/a", liste[^1].Note);
    }

    [Fact]
    public async Task Deux_liens_du_meme_site_restent_deux_envies()
    {
        var (carnet, _, _) = await Ouvrir();
        var liste = Textes.Liste("https://exemple.fr/a\nhttps://exemple.fr/b\nhttps://exemple.fr/a");
        var ajoutees = await carnet.Piocher(liste);
        Assert.Equal(2, ajoutees.Count);
        Assert.Empty(await carnet.Piocher(liste));
        await carnet.Retirer(ajoutees);
        Assert.Empty(carnet.Envies);
    }

    [Fact]
    public async Task Une_envie_deja_notee_se_reconnait()
    {
        var (carnet, _, _) = await Ouvrir();
        var envie = await carnet.Enregistrer(new Envie { Titre = "Aller au théâtre" });
        Assert.Equal(envie.Id, carnet.Semblable(" aller  au Theatre ")?.Id);
        Assert.Null(carnet.Semblable("Aller au théâtre demain"));
    }
}

public class SemaineEtJournalTests
{
    [Fact]
    public async Task La_semaine_type_commence_le_lundi_et_attend_trois_releves()
    {
        var (carnet, horloge, _) = await Ouvrir();
        // Le 10 juin 2026 est un mercredi.
        for (var i = 0; i < 25; i++)
        {
            await carnet.NoterHumeur(carnet.Aujourdhui.DayOfWeek == DayOfWeek.Saturday ? 5 : 2);
            horloge.Avancer(24);
        }
        horloge.Avancer(-24);
        var bilan = carnet.FaireLeBilan(14);
        Assert.Equal(DayOfWeek.Monday, bilan.Semaine[0].Jour);
        Assert.Equal(DayOfWeek.Sunday, bilan.Semaine[6].Jour);
        Assert.Equal(5.0, bilan.Semaine[5].Moyenne);
        Assert.True(bilan.SemaineParlante);
    }

    [Fact]
    public async Task Deux_samedis_ne_disent_rien()
    {
        var (carnet, horloge, _) = await Ouvrir();
        for (var i = 0; i < 14; i++) { await carnet.NoterHumeur(3); horloge.Avancer(24); }
        Assert.All(carnet.FaireLeBilan(90).Semaine, j => Assert.Null(j.Moyenne));
        Assert.False(carnet.FaireLeBilan(90).SemaineParlante);
    }

    [Fact]
    public async Task Le_journal_s_ecrit_du_plus_ancien_au_plus_recent()
    {
        var (carnet, horloge, _) = await Ouvrir();
        await carnet.AjouterLibre("Vélo", Categorie.Bouger, new DateOnly(2026, 6, 1), true, 4);
        await carnet.NoterHumeur(2, 1, "mal dormi\n\net il pleut");
        var activite = await carnet.Commencer(await carnet.Enregistrer(new Envie { Titre = "Marcher" }));
        horloge.Avancer(1);
        await carnet.Terminer(activite, 4, "au soleil");

        const string attendu = """
            Journal
            Du lundi 1er juin 2026 au mercredi 10 juin 2026

            Lundi 1er juin 2026
                     Vélo (humeur après : bien)

            Mercredi 10 juin 2026
              12:00  Humeur : pas terrible, énergie à plat
                     mal dormi
                     et il pleut
              13:00  Marcher (humeur : pas terrible, puis bien)
                     au soleil

            """;
        Assert.Equal(attendu.ReplaceLineEndings("\n"), carnet.EcrireLeJournal(DateOnly.MinValue, avecLesNotes: true));
        var court = carnet.EcrireLeJournal(new DateOnly(2026, 6, 10), avecLesNotes: false);
        Assert.DoesNotContain("Vélo", court);
        Assert.DoesNotContain("mal dormi", court);
    }

    [Fact]
    public void Le_premier_du_mois_s_ecrit_1er()
    {
        Assert.Equal("Vendredi 1er janvier 2027", Mots.Jour(new DateOnly(2027, 1, 1), new DateOnly(2026, 12, 25)));
        Assert.Equal("Jeudi 1er octobre", Mots.Jour(new DateOnly(2026, 10, 1), new DateOnly(2026, 12, 25)));
    }
}
