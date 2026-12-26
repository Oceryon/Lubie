using System.Net;
using System.Security.Cryptography;
using Lubie.Coeur;

namespace Lubie.Tests;

public sealed class MiseAJourTests : IDisposable
{
    private sealed class Appareil : IInstallateur
    {
        public bool Voulue { get; set; } = true;
        public bool Proposee { get; set; }
        public string AConfirmer { get; set; } = "";
        public bool Autorise { get; set; } = true;
        public bool DonneesComptees { get; set; }
        public int Accords, PlusTard;
        public List<string> Installes { get; } = [];
        public void DemanderLAccord() => Accords++;
        public void Installer(string fichier) => Installes.Add(File.ReadAllText(fichier));
        public void InstallerPlusTard() => PlusTard++;
    }

    /// <summary>GitHub, tel qu'il répond : « latest » renvoie vers l'étiquette, et chaque fichier vers son hébergement.</summary>
    private sealed class GitHub : HttpMessageHandler
    {
        public string Publiee = "2.0.0", Contenu = "la version 2", Hebergement = "https://release-assets.githubusercontent.com/";
        public string? Empreinte;
        public bool EnPanne, SansFichiers;
        public List<HttpRequestMessage> Demandes { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage d, CancellationToken arret)
        {
            lock (Demandes) Demandes.Add(d);
            if (EnPanne) throw new WebException("Pas de réseau");
            var adresse = d.RequestUri!.ToString();
            var r = new HttpResponseMessage(HttpStatusCode.OK);
            if (adresse == MiseAJour.Publications + "latest") Vers($"https://github.com/Oceryon/Lubie/releases/tag/v{Publiee}");
            else if (SansFichiers) r.StatusCode = HttpStatusCode.NotFound;
            else if (d.RequestUri.Host == "github.com") Vers(Hebergement + Path.GetFileName(d.RequestUri.AbsolutePath) + "?jeton=1");
            else if (adresse.Contains(".sha256")) r.Content = new StringContent($"{Empreinte ?? Convert.ToHexStringLower(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Contenu)))}  Lubie-{Publiee}.apk\n");
            else r.Content = new StringContent(Contenu);
            return Task.FromResult(r);
            void Vers(string ou) => (r.StatusCode, r.Headers.Location) = (HttpStatusCode.Found, new Uri(ou));
        }
    }

    private readonly string _dossier = Path.Combine(Path.GetTempPath(), "lubie-essai-" + Guid.NewGuid().ToString("N"));
    private readonly Appareil _appareil = new();
    private readonly GitHub _github = new();
    private readonly Horloge _horloge = new(Fabrique.Midi);
    private bool _occupee;

    private MiseAJour Lubie(string version = "1.6.0") => new(_appareil, _github, _dossier, version, _horloge, () => _occupee);

    public void Dispose() { if (Directory.Exists(_dossier)) Directory.Delete(_dossier, true); }

    [Fact]
    public async Task Quittee_elle_cherche_telecharge_et_s_installe()
    {
        var lubie = Lubie();
        Assert.True(await lubie.SeMettreAJour(default));
        Assert.Equal(["la version 2"], _appareil.Installes);
        Assert.True(lubie.SInstalle);
        _horloge.Avancer(1);
        Assert.False(lubie.SInstalle);
    }

    [Theory]
    [InlineData("2.0.0"), InlineData("2.0.1"), InlineData("10.0.0")]
    public async Task Une_version_egale_ou_plus_ancienne_ne_s_installe_pas(string ici)
    {
        var lubie = Lubie(ici);
        Assert.Equal("Tu as la dernière version.", await lubie.Chercher(true));
        Assert.True(await lubie.SeMettreAJour(default));
        Assert.Empty(_appareil.Installes);
    }

    [Fact]
    public async Task Un_fichier_qui_n_a_pas_la_bonne_empreinte_n_est_ni_installe_ni_garde()
    {
        _github.Empreinte = new string('0', 64);
        var lubie = Lubie();
        Assert.False(await lubie.SeMettreAJour(default));
        Assert.Contains("abîmée", await lubie.Maintenant());
        Assert.Empty(_appareil.Installes);
        Assert.Empty(Directory.GetFiles(_dossier, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task Elle_ne_joint_que_GitHub_et_ne_dit_que_son_nom()
    {
        await Lubie().SeMettreAJour(default);
        Assert.NotEmpty(_github.Demandes);
        Assert.All(_github.Demandes, d =>
        {
            Assert.Equal("https", d.RequestUri!.Scheme);
            Assert.True(d.RequestUri.Host is "github.com" or "release-assets.githubusercontent.com");
            Assert.Null(d.Content);
            Assert.Equal("Lubie", d.Headers.UserAgent.ToString());
            Assert.Single(d.Headers);
        });
    }

    [Theory]
    [InlineData("https://exemple.fr/"), InlineData("http://github.com/"), InlineData("https://faux-githubusercontent.com/"), InlineData("https://github.com.exemple.fr/")]
    public async Task Un_renvoi_vers_ailleurs_est_refuse(string ailleurs)
    {
        _github.Hebergement = ailleurs;
        var lubie = Lubie();
        await lubie.SeMettreAJour(default);
        Assert.Null(lubie.Nouvelle);
        Assert.Empty(_appareil.Installes);
        Assert.DoesNotContain(_github.Demandes, d => d.RequestUri!.ToString().StartsWith(ailleurs, StringComparison.Ordinal) && d.RequestUri.Query.Length > 0);
    }

    [Fact]
    public async Task Refusee_elle_ne_va_pas_sur_Internet()
    {
        var lubie = Lubie();
        lubie.Vouloir(false);
        lubie.Montrer(true);
        lubie.Montrer(false);
        Assert.True(await lubie.SeMettreAJour(default));
        Assert.Equal("", await lubie.Chercher(false));
        Assert.Empty(_github.Demandes);
        Assert.True(_appareil.Proposee);
    }

    [Fact]
    public async Task Elle_n_attend_pas_dix_minutes_apres_une_panne()
    {
        var lubie = Lubie();
        _github.EnPanne = true;
        Assert.Equal("GitHub ne répond pas. Réessaie plus tard.", await lubie.Chercher(true));
        _github.EnPanne = false;
        await lubie.Chercher(false);
        Assert.Equal("2.0.0", lubie.Nouvelle);

        var avant = _github.Demandes.Count(d => d.Method == HttpMethod.Head);
        await lubie.Chercher(false);
        Assert.Equal(avant, _github.Demandes.Count(d => d.Method == HttpMethod.Head));
        _horloge.Avancer(0.2);
        await lubie.Chercher(false);
        Assert.Equal(avant + 1, _github.Demandes.Count(d => d.Method == HttpMethod.Head));
    }

    [Fact]
    public async Task Sans_accord_ou_sur_un_forfait_elle_ne_telecharge_rien_d_elle_meme()
    {
        (_appareil.Autorise, _appareil.DonneesComptees) = (false, false);
        var lubie = Lubie();
        await lubie.Chercher(false);
        await lubie.SeMettreAJour(default);
        Assert.Null(await lubie.Maintenant());
        Assert.Equal(1, _appareil.Accords);

        (_appareil.Autorise, _appareil.DonneesComptees) = (true, true);
        Assert.True(await lubie.SeMettreAJour(default));
        Assert.False(Directory.Exists(_dossier));

        // Demandé d'un appui, c'est différent.
        Assert.Null(await lubie.Maintenant());
        Assert.Single(_appareil.Installes);
    }

    [Fact]
    public async Task Elle_ne_se_remplace_ni_sous_les_yeux_ni_pendant_une_saisie()
    {
        var lubie = Lubie();
        lubie.Montrer(true);
        Assert.True(await lubie.SeMettreAJour(default));
        lubie.Montrer(false);
        _occupee = true;
        Assert.False(await lubie.SeMettreAJour(default));
        Assert.Empty(_appareil.Installes);
        _occupee = false;
        Assert.True(await lubie.SeMettreAJour(default));
        Assert.Single(_appareil.Installes);
    }

    [Fact]
    public async Task Quand_le_telephone_veut_une_confirmation_elle_attend_qu_on_soit_la()
    {
        var lubie = Lubie();
        await lubie.SeMettreAJour(default);
        lubie.DemandeConfirmation();
        Assert.True(lubie.AConfirmer);
        Assert.False(lubie.SInstalle);
        var avant = _appareil.PlusTard;
        lubie.Montrer(false);
        Assert.Equal(avant, _appareil.PlusTard);
        Assert.True(await lubie.SeMettreAJour(default));
        Assert.Single(_appareil.Installes);

        // La suivante aura sa chance.
        _github.Publiee = "2.1.0";
        _horloge.Avancer(24);
        Assert.True(await lubie.SeMettreAJour(default));
        Assert.Equal(2, _appareil.Installes.Count);
        Assert.Equal("2.1.0", Path.GetFileName(Assert.Single(Directory.GetDirectories(_dossier))));
    }

    [Fact]
    public async Task Une_version_sans_ses_fichiers_attendra()
    {
        _github.SansFichiers = true;
        Assert.Equal("Tu as la dernière version.", await Lubie().Chercher(true));
    }

    [Fact]
    public async Task Prete_elle_s_installe_peu_apres_qu_on_l_a_quittee()
    {
        var lubie = Lubie();
        await lubie.SeMettreAJour(default);
        lubie.Montrer(true);
        var avant = _appareil.PlusTard;
        lubie.Montrer(false);
        Assert.Equal(avant + 1, _appareil.PlusTard);
    }
}
