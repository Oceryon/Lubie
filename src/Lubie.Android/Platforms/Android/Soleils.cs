using Android.App;
using Android.Appwidget;
using Android.Content;
using Android.Widget;

namespace Lubie.Mobile;

/// <summary>
/// Cinq soleils sur l'écran d'accueil : un appui ouvre Lubie, humeur notée. Rien du carnet n'y est montré.
/// Son nom ne change jamais : les soleils déjà posés disparaîtraient.
/// </summary>
[BroadcastReceiver(Name = "io.github.oceryon.thymos.Soleils", Label = "Comment ça va ?", Exported = false)]
[IntentFilter([AppWidgetManager.ActionAppwidgetUpdate])]
[MetaData(AppWidgetManager.MetaDataAppwidgetProvider, Resource = "@xml/soleils")]
public class Soleils : AppWidgetProvider
{
    private static readonly int[] Places = [Resource.Id.soleil_1, Resource.Id.soleil_2, Resource.Id.soleil_3, Resource.Id.soleil_4, Resource.Id.soleil_5];

    public override void OnUpdate(Context? contexte, AppWidgetManager? gestion, int[]? poses)
    {
        if (contexte is null || gestion is null || poses is null) return;
        var vue = new RemoteViews(contexte.PackageName, Resource.Layout.soleils);
        for (var i = 0; i < Places.Length; i++)
        {
            var message = MainActivity.MessageDeRaccourci(contexte, $"humeur-{i + 1}");
            vue.SetOnClickPendingIntent(Places[i], PendingIntent.GetActivity(contexte, i + 1, message, PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent));
        }
        gestion.UpdateAppWidget(poses, vue);
    }

    /// <summary>Demande à l'écran d'accueil de les poser, ce qu'il fait confirmer. Faux s'il ne sait pas le faire.</summary>
    public static bool Proposer(Context contexte) =>
        AppWidgetManager.GetInstance(contexte) is { IsRequestPinAppWidgetSupported: true } gestion
        && gestion.RequestPinAppWidget(new ComponentName(contexte, Java.Lang.Class.FromType(typeof(Soleils))), null, null);
}
