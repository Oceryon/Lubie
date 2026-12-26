using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Graphics.Drawables;
using Android.OS;
using Android.Views;
using AndroidX.Core.View;
using Lubie.Ecrans;

namespace Lubie.Mobile;

// SingleTask : un texte partagé depuis une autre appli arrive dans Lubie déjà ouverte, pas dans une deuxième copie.
// Nom gardé du temps où l'appli s'appelait Thymos : le changer ferait disparaître l'icône posée sur l'écran d'accueil.
[Activity(Name = "crc64da5183403a6b18a3.MainActivity", Theme = "@style/Maui.SplashTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTask,
    WindowSoftInputMode = SoftInput.AdjustResize,
    ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout
        | ConfigChanges.SmallestScreenSize | ConfigChanges.Density | ConfigChanges.Keyboard | ConfigChanges.KeyboardHidden)]
[IntentFilter([Intent.ActionSend], Categories = [Intent.CategoryDefault], DataMimeType = "text/plain")]
public class MainActivity : MauiAppCompatActivity
{
    private const string Raccourci = "io.github.oceryon.thymos.RACCOURCI";
    private const string Adresse = "adresse";

    protected override void OnCreate(Bundle? etat)
    {
        base.OnCreate(etat);
        PoserLesRaccourcis();
        Reveil.Prevoir(this, Reveil.ChaqueJour);
        SuivreLeClavier();
        // Rouverte depuis les applis récentes, l'activité reçoit encore son ancien message : il a déjà servi.
        if (etat is null && Intent is { } message && !message.Flags.HasFlag(ActivityFlags.LaunchedFromHistory)) Recevoir(message);
    }

    protected override void OnStart()
    {
        base.OnStart();
        Reveil.Versions.Montrer(true);
    }

    protected override void OnStop()
    {
        Reveil.Versions.Montrer(false);
        base.OnStop();
    }

    /// <summary>
    /// L'appli occupe tout l'écran, et Android n'y fait pas de place au clavier : il recouvrirait le champ où l'on écrit.
    /// Un témoin invisible, à part des vues que gère MAUI, apprend quand il s'ouvre et de combien.
    /// </summary>
    private void SuivreLeClavier()
    {
        if (Window?.DecorView is not ViewGroup fenetre) return;
        var temoin = new global::Android.Views.View(this);
        fenetre.AddView(temoin, 0, new ViewGroup.LayoutParams(0, 0));
        ViewCompat.SetOnApplyWindowInsetsListener(temoin, new Clavier());
    }

    private sealed class Clavier : Java.Lang.Object, IOnApplyWindowInsetsListener
    {
        public WindowInsetsCompat? OnApplyWindowInsets(global::Android.Views.View? temoin, WindowInsetsCompat? place)
        {
            if (temoin is not null && (ViewCompat.GetRootWindowInsets(temoin) ?? place) is { } tout)
            {
                int Bas(int genre) => tout.GetInsets(genre)?.Bottom ?? 0;
                // La page s'arrête déjà au-dessus de la barre de navigation, que le clavier recouvre.
                var hauteur = Math.Max(0, Bas(WindowInsetsCompat.Type.Ime()) - Bas(WindowInsetsCompat.Type.SystemBars()));
                PagePrincipale.Degager(hauteur / (temoin.Resources?.DisplayMetrics?.Density ?? 1));
            }
            return place;
        }
    }

    protected override void OnNewIntent(Intent? intent)
    {
        base.OnNewIntent(intent);
        if (intent is not null) Recevoir(intent);
    }

    private static void Recevoir(Intent message)
    {
        var adresse = message.Action switch
        {
            Intent.ActionSend => $"envies#recue?sujet={Champ(message, Intent.ExtraSubject)}&texte={Champ(message, Intent.ExtraText)}",
            // Une autre appli peut envoyer ce message : seules nos adresses passent. Au pire, elle noterait une humeur, et cela se verrait.
            Raccourci when message.GetStringExtra(Adresse) is "envies#nouvelle" or "journal"
                or "humeur-1" or "humeur-2" or "humeur-3" or "humeur-4" or "humeur-5" => message.GetStringExtra(Adresse),
            _ => null,
        };
        if (adresse is not null) IPlatformApplication.Current?.Services.GetRequiredService<Demandes>().Aller(adresse);
    }

    private static string Champ(Intent message, string nom)
    {
        var texte = message.GetCharSequenceExtra(nom) ?? "";
        // De quoi remplir un nom et une note ; au-delà, l'écran ralentirait pour rien.
        return Uri.EscapeDataString(texte.Length > 2000 ? texte[..2000] : texte);
    }

    /// <summary>De quoi ouvrir Lubie à cet endroit, depuis le menu de l'icône ou les soleils de l'écran d'accueil.</summary>
    internal static Intent MessageDeRaccourci(Context contexte, string adresse) =>
        new Intent(contexte, typeof(MainActivity)).SetAction(Raccourci).PutExtra(Adresse, adresse);

    /// <summary>Le menu de l'icône, quand on appuie longuement dessus.</summary>
    private void PoserLesRaccourcis()
    {
        if (GetSystemService(ShortcutService) is not ShortcutManager raccourcis) return;
        ShortcutInfo Un(string id, string nom, string adresse) => new ShortcutInfo.Builder(this, id)
            .SetShortLabel(nom)
            .SetIcon(Icon.CreateWithResource(this, ApplicationInfo!.Icon))
            .SetIntent(MessageDeRaccourci(this, adresse))
            .Build();
        raccourcis.SetDynamicShortcuts([Un("nouvelle", "Nouvelle envie", "envies#nouvelle"), Un("journal", "Journal", "journal")]);
    }
}
