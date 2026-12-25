using Thymos.Coeur;

namespace Thymos.Tests;

/// <summary>Une horloge qu'on avance à la main, à l'heure de Paris.</summary>
internal sealed class Horloge(DateTimeOffset depart) : TimeProvider
{
    public DateTimeOffset Instant { get; set; } = depart;
    public override DateTimeOffset GetUtcNow() => Instant.ToUniversalTime();
    public override TimeZoneInfo LocalTimeZone { get; } = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");
    public void Avancer(double heures) => Instant = Instant.AddHours(heures);
}

internal static class Fabrique
{
    public static readonly DateTimeOffset Midi = new(2026, 6, 10, 12, 0, 0, TimeSpan.FromHours(2));

    public static async Task<(Carnet, Horloge, StockageEnMemoire)> Ouvrir()
    {
        var stockage = new StockageEnMemoire();
        var horloge = new Horloge(Midi);
        var carnet = new Carnet(stockage, horloge);
        await carnet.Ouvrir();
        return (carnet, horloge, stockage);
    }

    public static async Task<Carnet> Rouvrir(IStockage stockage, Horloge horloge)
    {
        var carnet = new Carnet(stockage, horloge);
        await carnet.Ouvrir();
        return carnet;
    }

    public static Envie Envie(string titre, int minutes = 30, int effort = 2, Categorie categorie = Categorie.Bouger) =>
        new() { Id = titre, Titre = titre, Minutes = minutes, Effort = effort, Categorie = categorie, CreeLe = Midi };

    public static Activite Faite(string envie, int avant, int apres, double joursAvant = 10, Categorie categorie = Categorie.Bouger) => new()
    {
        EnvieId = envie, Titre = envie, Categorie = categorie, Etat = Etat.Faite, HumeurAvant = avant, HumeurApres = apres,
        FinLe = Midi.AddDays(-joursAvant), CreeLe = Midi.AddDays(-joursAvant),
    };
}
