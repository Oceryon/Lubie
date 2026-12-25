using System.Globalization;
using AndroidX.Core.View;
using Microsoft.AspNetCore.Components.WebView.Maui;
using Microsoft.Maui.Platform;
using Thymos.Coeur;
using Thymos.Ecrans;

namespace Thymos.Mobile;

public static class Demarrage
{
    public static MauiApp Creer()
    {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture = Mots.Francais;
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = Mots.Francais;

        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<Appli>();
        builder.Services.AddMauiBlazorWebView();
        builder.Services.AjouterThymos();
        builder.Services.AddSingleton<IStockage>(_ => new StockageSqlite(global::Android.App.Application.Context));
        builder.Services.AddSingleton<IAppareil, Telephone>();
        return builder.Build();
    }
}

public sealed class Appli : Application
{
    protected override Window CreateWindow(IActivationState? activationState)
    {
        var fenetre = new Window(new PagePrincipale()) { Title = "Thymos" };
        // Rouvert le lendemain, le téléphone montrerait sinon les idées de la veille.
        fenetre.Resumed += (_, _) => IPlatformApplication.Current?.Services.GetRequiredService<Carnet>().Rafraichir();
        return fenetre;
    }
}

/// <summary>Une seule page, qui montre les mêmes écrans que la version web.</summary>
public sealed class PagePrincipale : ContentPage
{
    // Les mêmes couleurs que --fond dans thymos.css : elles entourent la page, derrière les barres du téléphone.
    private static readonly Color Clair = Color.FromArgb("#eef2f8"), Sombre = Color.FromArgb("#0f1328");

    public PagePrincipale()
    {
        SafeAreaEdges = SafeAreaEdges.All;
        this.SetAppThemeColor(BackgroundColorProperty, Clair, Sombre);
        var vue = new BlazorWebView { HostPage = "wwwroot/index.html" };
        vue.SetAppThemeColor(BackgroundColorProperty, Clair, Sombre);
        vue.RootComponents.Add(new RootComponent { Selector = "#app", ComponentType = typeof(Racine) });
        Content = vue;
        Application.Current!.RequestedThemeChanged += (_, _) => AccorderLesBarres();
        Loaded += (_, _) => AccorderLesBarres();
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
    public string OuSontLesDonnees => "Tout reste sur ce téléphone, dans l'appli. La désinstaller efface le carnet.";

    public async Task Remettre(string nom, string contenu)
    {
        var chemin = Path.Combine(FileSystem.CacheDirectory, nom);
        await File.WriteAllTextAsync(chemin, contenu);
        await MainThread.InvokeOnMainThreadAsync(() => Share.Default.RequestAsync(new ShareFileRequest
        {
            Title = "Sauvegarde de Thymos",
            File = new ShareFile(chemin, "application/json"),
        }));
    }

    public void SuivreLeTheme(Theme theme) => MainThread.BeginInvokeOnMainThread(() =>
        Application.Current!.UserAppTheme = theme switch
        {
            Theme.Clair => AppTheme.Light,
            Theme.Sombre => AppTheme.Dark,
            _ => AppTheme.Unspecified,
        });
}
