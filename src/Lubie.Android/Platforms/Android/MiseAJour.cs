using Android.App;
using Android.App.Job;
using Android.Content;
using Android.Content.PM;
using Android.Net;
using Lubie.Coeur;
using Lubie.Ecrans;

namespace Lubie.Mobile;

/// <summary>Android réveille Lubie pour qu'elle se mette à jour : une fois par jour en Wi-Fi, et quelques minutes après qu'on l'a quittée.</summary>
[Service(Name = "io.github.oceryon.thymos.MiseAJour", Permission = "android.permission.BIND_JOB_SERVICE", Exported = false)]
public class Reveil : JobService
{
    public const int ChaqueJour = 1, Bientot = 2;
    private CancellationTokenSource? _arret;

    internal static MiseAJour Versions => IPlatformApplication.Current!.Services.GetRequiredService<IAppareil>().Versions!;

    public static void Prevoir(Context c, int numero)
    {
        // Redemandé à chaque ouverture, le délai d'un jour repartirait de zéro.
        if (c.GetSystemService(JobSchedulerService) is not JobScheduler horaires || horaires.GetPendingJob(numero) is not null) return;
        var b = new JobInfo.Builder(numero, new ComponentName(c, Java.Lang.Class.FromType(typeof(Reveil))));
        if (numero == ChaqueJour) b.SetPeriodic(24 * 3600_000L)!.SetRequiredNetworkType(NetworkType.Unmetered)!.SetRequiresBatteryNotLow(true);
        else b.SetMinimumLatency(120_000)!.SetOverrideDeadline(900_000);
        horaires.Schedule(b.Build()!);
    }

    public override bool OnStartJob(JobParameters? p)
    {
        var (versions, arret) = (Versions, _arret = new());
        _ = Task.Run(async () =>
        {
            var fait = true;
            try { fait = await versions.SeMettreAJour(arret.Token); }
            catch (Exception e) { global::Android.Util.Log.Warn("Lubie", $"Mise à jour : {e}"); }
            global::Android.Util.Log.Info("Lubie", $"Mise à jour : {versions.Nouvelle ?? "rien de neuf"}, {(fait ? "fini" : "plus tard")}");
            JobFinished(p, !fait);
        });
        return true;
    }

    public override bool OnStopJob(JobParameters? p) { _arret?.Cancel(); return true; }
}

/// <summary>Ce choix ne va pas dans le carnet : la mise à jour ne l'ouvre jamais.</summary>
internal sealed class Installateur : IInstallateur
{
    private static Context C => global::Android.App.Application.Context;

    public bool Voulue { get => Preferences.Default.Get("versions-voulues", true); set => Preferences.Default.Set("versions-voulues", value); }
    public bool Proposee { get => Preferences.Default.Get("versions-proposees", false); set => Preferences.Default.Set("versions-proposees", value); }
    public string AConfirmer { get => Preferences.Default.Get("version-a-confirmer", ""); set => Preferences.Default.Set("version-a-confirmer", value); }

    public bool Autorise => C.PackageManager?.CanRequestPackageInstalls() == true;
    public bool DonneesComptees => (C.GetSystemService(Context.ConnectivityService) as ConnectivityManager)?.IsActiveNetworkMetered == true;

    public void DemanderLAccord() => C.StartActivity(new Intent(global::Android.Provider.Settings.ActionManageUnknownAppSources,
        global::Android.Net.Uri.Parse($"package:{C.PackageName}")).AddFlags(ActivityFlags.NewTask));

    public void InstallerPlusTard() => Reveil.Prevoir(C, Reveil.Bientot);

    public void Installer(string fichier)
    {
        var installateur = C.PackageManager!.PackageInstaller;
        // Une demande restée sans réponse garderait trente mégaoctets pour rien.
        foreach (var s in installateur.MySessions) Abandonner(installateur, s.SessionId);
        var p = new PackageInstaller.SessionParams(PackageInstallMode.FullInstall);
        p.SetAppPackageName(C.PackageName);
        var taille = new FileInfo(fichier).Length;
        p.SetSize(taille);
        // Depuis Android 12, une appli peut se remplacer elle-même sans rien demander. C'est une demande, pas une garantie.
        if (OperatingSystem.IsAndroidVersionAtLeast(31)) p.SetRequireUserAction((int)PackageInstallUserAction.NotRequired);
        var numero = installateur.CreateSession(p);
        try
        {
            using var session = installateur.OpenSession(numero);
            using (var sortie = session.OpenWrite("Lubie.apk", 0, taille))
            {
                using (var entree = File.OpenRead(fichier)) entree.CopyTo(sortie);
                sortie.Flush();
                session.Fsync(sortie);
            }
            // Android complète ce message avec sa réponse : il doit rester modifiable, et ne viser que Lubie.
            var suite = PendingIntent.GetBroadcast(C, numero, new Intent(C, typeof(Installation)).SetPackage(C.PackageName),
                PendingIntentFlags.UpdateCurrent | (OperatingSystem.IsAndroidVersionAtLeast(31) ? PendingIntentFlags.Mutable : 0))!;
            session.Commit(suite.IntentSender);
        }
        catch (Exception e)
        {
            Abandonner(installateur, numero);
            throw new IOException(e.Message, e);
        }
    }

    internal static void Abandonner(PackageInstaller installateur, int numero)
    {
        try { installateur.AbandonSession(numero); }
        catch (Java.Lang.SecurityException) { } // Déjà finie.
    }
}

/// <summary>Reçoit la réponse d'Android. Fermé aux autres applis. En cas de succès, Lubie est déjà remplacée.</summary>
[BroadcastReceiver(Name = "io.github.oceryon.thymos.Installation", Exported = false)]
public class Installation : BroadcastReceiver
{
    public override void OnReceive(Context? c, Intent? reponse)
    {
        if (c is null || reponse is null) return;
        var etat = (PackageInstallStatus)reponse.GetIntExtra(PackageInstaller.ExtraStatus, (int)PackageInstallStatus.Failure);
        global::Android.Util.Log.Info("Lubie", $"Installation : {etat} {reponse.GetStringExtra(PackageInstaller.ExtraStatusMessage)}");
        if (etat == PackageInstallStatus.Success) return;
        var versions = Reveil.Versions;
        if (etat != PackageInstallStatus.PendingUserAction)
        {
            versions.Ratee(!versions.Visible ? null : etat == PackageInstallStatus.FailureAborted ? "Installation annulée. Rien n'a changé." : "Android a refusé la nouvelle version. Rien n'a changé.");
            return;
        }
#pragma warning disable CA1422 // La façon d'avant Android 13, la seule qui marche partout.
        if (versions.Visible && reponse.GetParcelableExtra(Intent.ExtraIntent) is Intent demande) { c.StartActivity(demande.AddFlags(ActivityFlags.NewTask)); return; }
#pragma warning restore CA1422
        // Android n'ouvre pas de fenêtre pour une appli qu'on ne regarde pas.
        Installateur.Abandonner(c.PackageManager!.PackageInstaller, reponse.GetIntExtra(PackageInstaller.ExtraSessionId, 0));
        versions.DemandeConfirmation();
    }
}
