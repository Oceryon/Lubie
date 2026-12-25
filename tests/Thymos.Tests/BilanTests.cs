using Thymos.Coeur;
using static Thymos.Tests.Fabrique;

namespace Thymos.Tests;

public class BilanTests
{
    private static readonly TimeZoneInfo Paris = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");

    private static Humeur Le(double joursAvant, int niveau) => new() { Le = Midi.AddDays(-joursAvant), Niveau = niveau };

    private static Bilan Faire(Humeur[]? humeurs = null, Activite[]? activites = null, Envie[]? envies = null, int jours = 30) =>
        Bilan.De(humeurs ?? [], activites ?? [], envies ?? [], Midi, Paris, jours);

    [Fact]
    public void Les_jours_sans_releve_restent_vides()
    {
        var b = Faire([Le(0, 4), Le(2, 2)], jours: 7);
        Assert.Equal(7, b.Jours.Count);
        Assert.Equal([null, null, null, null, 2.0, null, 4.0], b.Jours.Select(j => j.Moyenne));
    }

    [Fact]
    public void Un_jour_tres_releve_ne_pese_pas_plus_qu_un_autre()
    {
        var b = Faire([Le(1, 1), Le(1, 1), Le(1, 1), Le(0, 5)]);
        Assert.Equal(3.0, b.HumeurMoyenne);
    }

    [Fact]
    public void Un_releve_de_minuit_passe_compte_pour_le_jour_local()
    {
        // 22 h 30 en temps universel, donc 0 h 30 à Paris.
        var h = new Humeur { Le = new DateTimeOffset(2026, 6, 9, 22, 30, 0, TimeSpan.Zero), Niveau = 5 };
        Assert.Equal(5.0, Faire([h]).Jours[^1].Moyenne);
    }

    [Fact]
    public void Il_faut_trois_fois_pour_parler_d_effet()
    {
        var b = Faire(activites: [Faite("marche", 2, 4), Faite("Marche ", 3, 4), Faite("marche", 3, 2), Faite("sieste", 1, 5)]);
        var marche = Assert.Single(b.ParActivite);
        Assert.Equal((3, 2, 1), (marche.Effet.Fois, marche.Effet.Hausses, marche.Effet.Baisses));
        Assert.Equal(4, b.RelevesAvantApres);
    }

    [Fact]
    public void Un_genre_se_montre_s_il_dit_plus_que_ses_activites()
    {
        Assert.Empty(Faire(activites: [Faite("marche", 2, 4), Faite("marche", 3, 4), Faite("marche", 3, 2)]).ParCategorie);
        Assert.Single(Faire(activites: [Faite("marche", 2, 4), Faite("vélo", 3, 4), Faite("marche", 3, 2)]).ParCategorie);
    }

    [Fact]
    public void Une_envie_dort_apres_trois_semaines_sauf_si_elle_est_prevue()
    {
        Envie[] envies =
        [
            Envie("dort") with { CreeLe = Midi.AddDays(-40) },
            Envie("prevue") with { CreeLe = Midi.AddDays(-40) },
            Envie("faite") with { CreeLe = Midi.AddDays(-40) },
            Envie("neuve"),
        ];
        var b = Faire(activites: [new Activite { EnvieId = "prevue" }, Faite("faite", 3, 3, 5)], envies: envies);
        Assert.Equal("dort", Assert.Single(b.Endormies).Envie.Titre);
    }

    [Fact]
    public void Une_periode_difficile_demande_plusieurs_jours_bas()
    {
        Assert.False(Faire([Le(0, 1), Le(1, 1)]).PeriodeDifficile);
        Assert.True(Faire([Le(0, 1), Le(1, 2), Le(3, 1), Le(5, 2), Le(8, 1)]).PeriodeDifficile);
        Assert.False(Faire([Le(0, 1), Le(1, 2), Le(3, 3), Le(5, 4), Le(8, 3)]).PeriodeDifficile);
    }

    [Theory]
    [InlineData(15, "15 min")]
    [InlineData(60, "1 h")]
    [InlineData(90, "1 h 30")]
    [InlineData(240, "Demi-journée")]
    [InlineData(480, "Journée")]
    public void Les_durees_se_lisent(int minutes, string attendu) => Assert.Equal(attendu, Mots.Duree(minutes));

    [Fact]
    public void Les_jours_se_lisent()
    {
        var jour = new DateOnly(2026, 6, 10);
        Assert.Equal("Demain", Mots.Jour(jour.AddDays(1), jour));
        Assert.Equal("Dimanche 14 juin", Mots.Jour(new DateOnly(2026, 6, 14), jour));
    }
}
