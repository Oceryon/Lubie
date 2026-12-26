using System.Globalization;
using AndroidX.Core.View;
using Microsoft.AspNetCore.Components.WebView.Maui;
using Microsoft.Maui.Platform;
using Lubie.Coeur;
using Lubie.Ecrans;

namespace Lubie.Mobile;

public static class Demarrage
{
    public static MauiApp Creer()
    {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture = Mots.Francais;
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = Mots.Francais;

        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<Appli>();
        builder.Services.AddMauiBlazorWebView();
        builder.Services.AjouterLubie();
        builder.Services.AddSingleton<IStockage>(_ => new StockageSqlite(global::Android.App.Application.Context));
        builder.Services.AddSingleton<IAppareil, Telephone>();
        return builder.Build();
    }
}

public sealed class Appli : Application
{
    private PagePrincipale? _page;

    protected override Window CreateWindow(IActivationState? activationState)
    {
        // Android a recréé l'écran : MAUI laisse vivre l'ancienne page web, qui se redessinerait pour personne.
        _page?.Fermer();
        _page = new PagePrincipale();
        var fenetre = new Window(_page) { Title = "Lubie" };
        // Rouvert le lendemain, le téléphone montrerait sinon les idées de la veille.
        fenetre.Resumed += (_, _) => IPlatformApplication.Current?.Services.GetRequiredService<Carnet>().Rafraichir();
        return fenetre;
    }
}

/// <summary>Une seule page, qui montre les mêmes écrans que la version web.</summary>
public sealed class PagePrincipale : ContentPage
{
    // Les mêmes couleurs que --fond dans lubie.css : elles entourent la page, derrière les barres du téléphone.
    private static readonly Color Clair = Color.FromArgb("#eef2f8"), Sombre = Color.FromArgb("#0f1328");

    private readonly BlazorWebView _vue;

    public PagePrincipale()
    {
        SafeAreaEdges = SafeAreaEdges.All;
        this.SetAppThemeColor(BackgroundColorProperty, Clair, Sombre);
        _vue = new BlazorWebView { HostPage = "wwwroot/index.html" };
        // La page qui montre le carnet n'a pas droit à Internet, comme quand Lubie n'en avait pas la permission.
        _vue.BlazorWebViewInitialized += (_, e) =>
        {
            e.WebView.Settings.BlockNetworkLoads = true;
            global::Android.Util.Log.Info("Lubie", $"Page coupée d'Internet : {e.WebView.Settings.BlockNetworkLoads}");
        };
        _vue.SetAppThemeColor(BackgroundColorProperty, Clair, Sombre);
        _vue.RootComponents.Add(new RootComponent { Selector = "#app", ComponentType = typeof(Racine) });
        Content = _vue;
        Application.Current!.RequestedThemeChanged += (_, _) => AccorderLesBarres();
        Loaded += (_, _) => AccorderLesBarres();
    }

    public void Fermer() => _vue.Handler?.DisconnectHandler();

    /// <summary>Laisse la place du clavier en bas de la page.</summary>
    public static void Degager(double hauteur)
    {
        if (Application.Current?.Windows.FirstOrDefault()?.Page is PagePrincipale page) page._vue.Margin = new Thickness(0, 0, 0, hauteur);
    }

    /// <summary>
    /// D'ordinaire, retour remonte l'historique de la page, ce qui ferme la feuille. Mais Android ne remonte pas vers une page
    /// que personne n'a touchée : ouverte par un partage, la feuille laisserait retour quitter l'appli.
    /// </summary>
    protected override bool OnBackButtonPressed()
    {
        var feuilles = IPlatformApplication.Current!.Services.GetRequiredService<Feuilles>();
        if (!feuilles.Ouverte || _vue.Handler?.PlatformView is global::Android.Webkit.WebView page && page.CanGoBack()) return base.OnBackButtonPressed();
        _ = feuilles.FermerLaDerniere();
        return true;
    }

    /// <summary>Des icônes sombres sur fond clair, et l'inverse.</summary>
    private static void AccorderLesBarres()
    {
        if (Platform.CurrentActivity?.Window is not { } fenetre) return;
        var clair = Application.Current!.RequestedTheme != AppTheme.Dark;
        // Depuis Android 15, les barres sont transparentes et laissent voir la page ; avant, elles ont leur propre couleur.
        if (!OperatingSystem.IsAndroidVersionAtLeast(35))
        {
            var fond = (clair ? Clair : Sombre).ToPlatform();
            fenetre.SetStatusBarColor(fond);
            fenetre.SetNavigationBarColor(fond);
        }
        if (WindowCompat.GetInsetsController(fenetre, fenetre.DecorView) is not { } barres) return;
        barres.AppearanceLightStatusBars = clair;
        barres.AppearanceLightNavigationBars = clair;
    }
}

internal sealed class Telephone : IAppareil
{
    public Telephone(Feuilles feuilles, Moment moment, Messages messages)
    {
        Versions = new MiseAJour(new Installateur(), new HttpClientHandler { AllowAutoRedirect = false }, Path.Combine(FileSystem.CacheDirectory, "versions"),
            Nouveautes.Version, TimeProvider.System, () => feuilles.Ouverte || moment.Ecrit);
        Versions.Dit += texte => messages.Dire(texte);
    }

    public MiseAJour Versions { get; }

    public string OuSontLesDonnees => "Tout reste sur ce téléphone, dans l'appli. La désinstaller efface le carnet.";

    public bool SaitPoserLesSoleils => true;

    public Task<bool> PoserLesSoleils() => MainThread.InvokeOnMainThreadAsync(() => Soleils.Proposer(Platform.CurrentActivity ?? global::Android.App.Application.Context));

    public async Task Remettre(string nom, string contenu, string type, string titre)
    {
        var chemin = Path.Combine(FileSystem.CacheDirectory, nom);
        await File.WriteAllTextAsync(chemin, contenu);
        await MainThread.InvokeOnMainThreadAsync(() => Share.Default.RequestAsync(new ShareFileRequest
        {
            Title = titre,
            File = new ShareFile(chemin, type),
        }));
    }

    /// <summary>Un fichier partagé passe par le cache de l'appli, où il resterait après « Tout effacer ».</summary>
    public void Oublier()
    {
        foreach (var fichier in Directory.EnumerateFiles(FileSystem.CacheDirectory, "lubie-*", SearchOption.AllDirectories).ToList())
        {
            try { File.Delete(fichier); }
            catch (IOException) { } // Une autre appli le lit encore : Android videra le cache.
        }
    }

    public void SuivreLeTheme(Theme theme) => MainThread.BeginInvokeOnMainThread(() =>
        Application.Current!.UserAppTheme = theme switch
        {
            Theme.Clair => AppTheme.Light,
            Theme.Sombre => AppTheme.Dark,
            _ => AppTheme.Unspecified,
        });
}
