using Thymos.Coeur;

namespace Thymos.Tests;

public class TextesTests
{
    [Theory]
    [InlineData("rien ici", "rien ici")]
    [InlineData("voir https://a.fr/x.", "voir |[https://a.fr/x]|.")]
    [InlineData("(https://a.fr)", "(|[https://a.fr]|)")]
    [InlineData("https://fr.wikipedia.org/wiki/Mer_(eau) puis http://b.fr", "[https://fr.wikipedia.org/wiki/Mer_(eau)]| puis |[http://b.fr]")]
    [InlineData("javascript:alert(1) file:///c", "javascript:alert(1) file:///c")]
    [InlineData("", "")]
    public void Les_liens_se_detachent_sans_rien_perdre(string note, string attendu)
    {
        var morceaux = Textes.Decouper(note);
        Assert.Equal(attendu, string.Join('|', morceaux.Select(m => m.Lien is null ? m.Texte : $"[{m.Lien}]")));
        Assert.Equal(note, string.Concat(morceaux.Select(m => m.Texte)));
    }

    [Theory]
    [InlineData("Écouter Françoise", "ecouter", true)]
    [InlineData("Écouter Françoise", "FRANCOISE éc", true)]
    [InlineData("Écouter Françoise", "", true)]
    [InlineData("Écouter Françoise", "écouter mer", false)]
    public void La_recherche_ignore_accents_et_majuscules(string texte, string recherche, bool attendu) =>
        Assert.Equal(attendu, Textes.Contient(texte, recherche));

    [Theory]
    [InlineData("Expo Miró", "https://musee.fr/miro", "Expo Miró", "https://musee.fr/miro")]
    [InlineData(null, "Un café à tester : https://cafe.fr", "Un café à tester", "Un café à tester : https://cafe.fr")]
    [InlineData(null, "https://www.cafe.fr/menu", "cafe.fr", "https://www.cafe.fr/menu")]
    [InlineData(null, "Apprendre le ukulélé", "Apprendre le ukulélé", "")]
    [InlineData("  ", "\n\n Deuxième ligne \nsuite", "Deuxième ligne", "Deuxième ligne \nsuite")]
    [InlineData(null, null, "", "")]
    public void Un_texte_partage_devient_une_envie(string? sujet, string? texte, string titre, string note)
    {
        var envie = Textes.EnvieRecue(sujet, texte);
        Assert.Equal((titre, note), (envie.Titre, envie.Note));
    }

    [Fact]
    public void Un_long_texte_partage_n_est_pas_perdu()
    {
        var long_ = new string('a', 300);
        Assert.Equal((120, long_), (Textes.EnvieRecue(null, long_).Titre.Length, Textes.EnvieRecue(null, long_).Note));
        Assert.Equal(long_, Textes.EnvieRecue(long_, null).Note);
    }
}
