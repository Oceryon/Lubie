"""Se sert de Lubie sur un Android branché ou simulé, comme le ferait quelqu'un.

    python outils/essai-android.py Lubie.apk dossier-des-captures [version-precedente.apk [version-qui-se-croit-ancienne.apk]]

ATTENTION : il efface les données de Lubie sur l'appareil. À lancer sur un simulateur.
Avec la version précédente, il vérifie d'abord que la mise à jour garde le carnet.
Avec une version qui se croit 1.0.0, il vérifie qu'elle trouve la version publiée et s'installe seule.
"""
import re
import subprocess
import sys
import time
import xml.etree.ElementTree as ET
from pathlib import Path

APPLI = "io.github.oceryon.thymos"
apk, captures = sys.argv[1], Path(sys.argv[2])
precedente = sys.argv[3] if len(sys.argv) > 3 else None
ancienne = sys.argv[4] if len(sys.argv) > 4 else None
captures.mkdir(parents=True, exist_ok=True)


def adb(*arguments, binaire=False):
    r = subprocess.run(["adb", *arguments], capture_output=True, timeout=120)
    if r.returncode:
        raise RuntimeError(f"adb {' '.join(arguments)} : {r.stderr.decode(errors='replace')}")
    return r.stdout if binaire else r.stdout.decode("utf-8", errors="replace")


def ecran():
    """Tout ce qu'Android voit à l'écran : le texte de chaque élément, et où il est."""
    for _ in range(3):
        try:
            adb("shell", "uiautomator", "dump", "/sdcard/ecran.xml")
            brut = adb("exec-out", "cat", "/sdcard/ecran.xml", binaire=True)
            elements = []
            for n in ET.fromstring(brut).iter("node"):
                x1, y1, x2, y2 = map(int, re.findall(r"-?\d+", n.get("bounds")))
                texte = (n.get("text") or n.get("content-desc") or "").replace("\xa0", " ").strip()
                if texte and x2 > x1 and y2 > y1:
                    elements.append((texte, (x1 + x2) // 2, (y1 + y2) // 2))
            return elements
        except (RuntimeError, ET.ParseError):
            time.sleep(1)
    return []


def attendre(texte, delai=30):
    fin = time.time() + delai
    while True:
        elements = ecran()
        for exact in (True, False):
            for t, x, y in elements:
                if t == texte or not exact and texte in t:
                    return x, y
        if time.time() > fin:
            raise AssertionError(f"« {texte} » introuvable. À l'écran : {[e[0] for e in elements]}")
        time.sleep(1)


def toucher(texte):
    x, y = attendre(texte)
    adb("shell", "input", "tap", str(x), str(y))
    time.sleep(1)


def absent(texte):
    assert not any(texte in t for t, _, _ in ecran()), f"« {texte} » devrait avoir disparu"


def serie():
    """« 1.5 » quand la 1.5.1 est installée."""
    return version().rpartition(".")[0]


def version():
    return re.search(r"versionName=([\d.]+)", adb("shell", "dumpsys", "package", APPLI))[1]


def capturer(nom):
    (captures / f"{nom}.png").write_bytes(adb("exec-out", "screencap", "-p", binaire=True))


def lancer():
    adb("shell", "am", "start", "-W", "-n", activite())


def activite():
    return adb("shell", "cmd", "package", "resolve-activity", "--brief", APPLI).split()[-1]


def envoyer(action, *reste):
    """Un message comme en envoient les autres applis et le menu de l'icône."""
    adb("shell", "am", "start", "-W", "-a", action, "-n", activite(), *reste)


def choisir_le_fichier(nom):
    """Dans le sélecteur d'Android, dont les mots sont en anglais sur le simulateur."""
    time.sleep(3)
    for _ in range(4):
        textes = [t for t, _, _ in ecran()]
        if any(nom in t for t in textes):
            return toucher(nom)
        if "Show roots" in textes:
            toucher("Show roots")
            toucher("Downloads")
        time.sleep(2)
    attendre(nom, 5)


def dire(texte):
    print(texte, flush=True)


def partage_recu():
    adb("shell", "am", "force-stop", APPLI)
    partager("Visiter le phare https://exemple.fr/phare")
    attendre("Visiter le phare")
    capturer("7-partage-recu")
    adb("shell", "input", "keyevent", "BACK")
    time.sleep(1)
    absent("Nouvelle envie")
    attendre("Piocher des idées")

    # Déjà sur l'écran des envies : la feuille doit s'ouvrir là aussi.
    partager("Apprendre le ukulele")
    toucher("30 min")
    for _ in range(3):
        adb("shell", "input", "swipe", "500", "1700", "500", "500", "300")
    toucher("Enregistrer")
    attendre("Piocher des idées")
    absent("Nouvelle envie")
    attendre("Apprendre le ukulele")
    dire("Un texte partagé devient une envie, appli fermée ou ouverte")


def partager(texte):
    envoyer("android.intent.action.SEND", "-t", "text/plain", "--es", "android.intent.extra.TEXT", f"'{texte}'")
    attendre("Nouvelle envie", 60)


def ecran_recree():
    """Changer la taille du texte recrée l'écran. L'ancienne page, restée en vie, prenait pour elle ce qui arrive ensuite."""
    rouvrir("Bilan")
    for taille in ("1.15", "1.0"):
        adb("shell", "settings", "put", "system", "font_scale", taille)
        time.sleep(6)
    for texte in ("Nager au lac", "Ranger la cave"):
        partager(texte)
        attendre(texte)
        adb("shell", "input", "keyevent", "BACK")
        time.sleep(1)
    envoyer("io.github.oceryon.thymos.RACCOURCI", "--es", "adresse", "journal")
    attendre("Ajouter un moment passé")
    dire("L'écran recréé reçoit les partages et les raccourcis")


def raccourcis_de_l_icone():
    assert "Nouvelle envie" in adb("shell", "dumpsys", "shortcut"), "les raccourcis de l'icône manquent"
    envoyer("io.github.oceryon.thymos.RACCOURCI", "--es", "adresse", "journal")
    attendre("Ajouter un moment passé")
    # Une autre appli ne peut pas mener ailleurs.
    envoyer("io.github.oceryon.thymos.RACCOURCI", "--es", "adresse", "reglages")
    time.sleep(2)
    attendre("Ajouter un moment passé")
    dire("Les raccourcis mènent où il faut, et nulle part ailleurs")


def reprise():
    """Reprendre une sauvegarde dans une appli vide."""
    adb("shell", "pm", "clear", APPLI)
    adb("push", str(Path(__file__).parent.parent / "publication" / "demo.json"), "/sdcard/Download/lubie-demo.json")
    adb("shell", "content", "call", "--method", "scan_volume", "--uri", "content://media", "--arg", "external_primary")
    lancer()
    attendre("Comment ça va ?", 60)
    toucher("Réglages")
    tout_en_bas()
    toucher("Reprendre une sauvegarde")
    choisir_le_fichier("lubie-demo.json")
    tout_en_haut()
    attendre("Alix")
    capturer("8-reprise")
    toucher("Envies")
    attendre("Cuisiner un plat")
    toucher("Bilan")
    toucher("Ouvrir le journal")
    attendre("Ajouter un moment passé")
    capturer("9-journal")
    dire("Une sauvegarde se reprend dans une appli neuve")


def bandeau(image):
    """Le message du bas, reconnu à son fond sombre : une colonne pleine, plus haute que n'importe quelle lettre. En thème clair."""
    large, haut = (int.from_bytes(image[i:i + 4], "little") for i in (0, 4))
    points = image[len(image) - large * haut * 4:]
    for x in range(large // 10, large * 4 // 10, large // 100):
        suite = 0
        for y in range(haut * 70 // 100, haut * 88 // 100):
            d = (y * large + x) * 4
            bord = (y * large + large // 50) * 4  # Clair dans Lubie, sombre sur l'écran d'accueil.
            suite = suite + 1 if sum(points[d:d + 3]) < 130 and sum(points[bord:bord + 3]) > 600 else 0
            if suite > haut // 45:
                return True
    return False


def voir_le_message():
    """« uiautomator » attend un écran immobile : juste après l'ouverture il peut rester bloqué huit secondes, plus que le message. L'image, elle, vient tout de suite."""
    fin = time.time() + 25
    while not bandeau(adb("exec-out", "screencap", binaire=True)):
        assert time.time() < fin, "l'appui sur le soleil n'a pas été confirmé"
        time.sleep(0.5)


def soleils_de_l_accueil():
    """Posés depuis les réglages, ils notent l'humeur d'un appui, appli fermée ou ouverte."""
    rouvrir("Réglages")
    for _ in range(4):
        if any(t == "Poser les soleils" for t, _, _ in ecran()):
            break
        adb("shell", "input", "swipe", "500", "1400", "500", "900", "300")
    toucher("Poser les soleils")
    time.sleep(3)
    capturer("16-poser")
    # Le bouton change de nom d'une version d'Android à l'autre.
    noms = [t for t, _, _ in ecran() if t.lower() in ("add to home screen", "add automatically", "add")]
    assert noms, f"rien pour poser les soleils : {[e[0] for e in ecran()]}"
    toucher(noms[-1])
    adb("shell", "input", "keyevent", "HOME")
    time.sleep(3)
    # Pas d'arrêt forcé : depuis Android 15, il grise ce que l'appli a posé jusqu'à sa prochaine ouverture.
    adb("shell", "am", "kill", APPLI)
    for _ in range(3):
        if any(t == "Au plus haut" for t, _, _ in ecran()):
            break
        adb("shell", "input", "swipe", "900", "1000", "150", "1000", "200")
        time.sleep(2)
    capturer("17-soleils")
    toucher("Au plus haut")
    voir_le_message()
    capturer("18-note")
    toucher("Bilan")
    adb("shell", "input", "keyevent", "HOME")
    time.sleep(2)
    toucher("Pas terrible")
    attendre("Noté : pas terrible")
    attendre("Comment ça va ?")
    adb("shell", "cmd", "uimode", "night", "yes")
    adb("shell", "input", "keyevent", "HOME")
    time.sleep(3)
    capturer("19-soleils-nuit")
    adb("shell", "cmd", "uimode", "night", "no")
    dire("Un soleil de l'écran d'accueil note l'humeur")


def hors_ligne():
    """Sans réseau, tout marche, et la recherche d'une version le dit sans rien casser."""
    adb("shell", "cmd", "connectivity", "airplane-mode", "enable")
    rouvrir("Réglages")
    trouver("Chercher une nouvelle version")
    capturer("20-mises-a-jour")
    toucher("Chercher une nouvelle version")
    attendre("GitHub ne répond pas", 30)
    adb("shell", "cmd", "connectivity", "airplane-mode", "disable")
    journal = adb("logcat", "-d", "-s", "Lubie:I")
    assert "Page coupée d'Internet : True" in journal, f"la page qui montre le carnet peut aller sur Internet : {journal[-400:]}"
    # Le réseau met un moment à revenir.
    fin = time.time() + 90
    while not any("Tu as la dernière version" in t for t, _, _ in ecran()):
        assert time.time() < fin, "la recherche ne marche pas, réseau revenu"
        if any(t == "Chercher une nouvelle version" for t, _, _ in ecran()):
            toucher("Chercher une nouvelle version")
        time.sleep(1)
    dire("Hors ligne la recherche le dit, et la page du carnet n'a pas accès à Internet")


def trouver(texte):
    """Descend jusqu'à ce que ce texte soit à l'écran, loin des bords."""
    for _ in range(8):
        if any(texte in t and 400 < y < 2000 for t, _, y in ecran()):
            return
        adb("shell", "input", "swipe", "500", "1500", "500", "900", "400")
        time.sleep(1)
    raise AssertionError(f"« {texte} » introuvable")


def toute_seule():
    """L'appli dépassée trouve la version publiée et s'installe sans que personne ne la regarde ni ne confirme."""
    def heure():
        return adb("shell", "date", "+%m-%d_%H:%M:%S.000").strip().replace("_", " ")

    def journal():
        return adb("logcat", "-d", "-T", depuis, "-s", "Lubie:I")

    def reveiller(numero):
        # Le système attend parfois encore que l'appli quitte l'écran.
        for _ in range(20):
            r = subprocess.run(["adb", "shell", "cmd", "jobscheduler", "run", "-f", APPLI, str(numero)], capture_output=True, timeout=120)
            rendu = (r.stdout + r.stderr).decode(errors="replace")
            if "Running job" in rendu:
                break
            time.sleep(2)
        else:
            raise AssertionError(f"Android ne réveille pas Lubie : {rendu}")
        fin = time.time() + 240
        while version() == "1.0.0":
            assert time.time() < fin, f"la nouvelle version ne s'est pas installée : {journal()[-800:]}"
            time.sleep(2)
        # Le numéro change avant la fin du remplacement, et Android ferme aussitôt une appli rouverte trop tôt (« currently frozen »).
        time.sleep(8)
        assert "PendingUserAction" not in journal(), f"Android a demandé une confirmation : {journal()[-600:]}"

    def accueil():
        adb("shell", "input", "keyevent", "KEYCODE_HOME")
        time.sleep(3)

    adb("uninstall", APPLI)
    adb("install", ancienne)
    assert version() == "1.0.0", version()
    depuis = heure()
    lancer()
    attendre("Comment ça va ?", 90)
    toucher("Pas terrible")
    trouver("Continuer")
    capturer("21-proposition")
    toucher("Continuer")
    toucher("Allow from this source")
    capturer("22-accord")
    # Android ferme parfois l'appli à qui il donne ce droit.
    adb("shell", "input", "keyevent", "BACK")
    time.sleep(2)
    lancer()
    attendre("Comment ça va ?", 60)
    absent("Continuer")
    rouvrir("Réglages")
    trouver("Installer Lubie")
    capturer("23-version-trouvee")
    accueil()
    reveiller(2)
    apres = version()
    lancer()
    attendre("Comment ça va ?", 90)
    toucher("Bilan")
    toucher("Ouvrir le journal")
    attendre("Pas terrible")
    dire(f"Quittée, l'appli passe seule de la 1.0.0 à la {apres}, sans rien demander, et garde le carnet")

    # Une fois par jour, même si personne ne l'ouvre : Lubie n'est plus en mémoire et n'a rien téléchargé.
    # Android demande une confirmation à qui s'est déjà remplacé il y a moins de trente secondes.
    time.sleep(35)
    adb("uninstall", APPLI)
    adb("install", ancienne)
    lancer()
    attendre("Comment ça va ?", 90)
    accueil()
    adb("shell", "am", "kill", APPLI)
    adb("shell", "appops", "set", APPLI, "REQUEST_INSTALL_PACKAGES", "allow")
    depuis = heure()
    reveiller(1)
    lancer()
    attendre("Comment ça va ?", 90)
    dire(f"Réveillée par Android sans avoir été ouverte, elle passe à la {version()}")


def rouvrir(ecran_voulu):
    adb("shell", "am", "force-stop", APPLI)
    lancer()
    attendre("Comment ça va ?", 60)
    toucher(ecran_voulu)


def journal_emporte():
    rouvrir("Bilan")
    toucher("Ouvrir le journal")
    toucher("Emporter")
    toucher("Créer le fichier")
    ailleurs()
    capturer("10-journal-emporte")
    assert fichiers_en_cache(), "le journal partagé devrait passer par le cache"
    adb("shell", "input", "keyevent", "BACK")
    dire("Le journal se partage en texte")


def limite_et_liste():
    rouvrir("Envies")
    attendre("Plus que")
    for _ in range(3):
        adb("shell", "input", "swipe", "500", "1700", "500", "500", "300")
    toucher("Coller une liste")
    capturer("11-liste")
    adb("shell", "input", "keyevent", "BACK")
    time.sleep(1)
    absent("Ta liste")
    dire("La date limite se voit, la liste s'ouvre et se referme")


def tout_en_bas():
    for _ in range(3):
        adb("shell", "input", "swipe", "500", "1700", "500", "500", "300")


def tout_en_haut():
    for _ in range(3):
        adb("shell", "input", "swipe", "500", "600", "500", "1800", "300")


def hauteur(texte):
    """Où se trouve ce texte, de 0 en haut de l'écran à 1 en bas."""
    _, y = attendre(texte, 5)
    return y / int(re.findall(r"x(\d+)", adb("shell", "wm", "size"))[-1])


def au_dessus_du_clavier(*textes):
    """Le clavier de ces téléphones commence à 62 % de l'écran : ce qui est plus bas est caché."""
    fin = time.time() + 15
    while True:
        ou = {texte: round(hauteur(texte), 2) for texte in textes}
        if max(ou.values()) < 0.61:
            return
        assert time.time() < fin, f"sous le clavier : {ou}"
        time.sleep(1)


def clavier():
    """La feuille monte avec le clavier, puis redescend : le champ et le bouton restent visibles."""
    rouvrir("Envies")
    tout_en_bas()
    toucher("Coller une liste")
    avant = hauteur("Ajouter à ma réserve")
    assert avant > 0.75, f"la feuille devrait commencer en bas : {avant}"
    toucher("Ta liste")
    au_dessus_du_clavier("Ta liste", "Ajouter à ma réserve")
    capturer("14-clavier")
    adb("shell", "input", "keyevent", "BACK")
    time.sleep(3)
    apres = hauteur("Ajouter à ma réserve")
    capturer("15-clavier-ferme")
    assert abs(apres - avant) < 0.02, f"la feuille n'est pas redescendue : {avant} puis {apres}"
    adb("shell", "input", "keyevent", "BACK")
    dire("Le clavier ne recouvre pas ce qu'on écrit")


def ecrire(champ, texte):
    """Dans le champ qui porte cette étiquette, puis Entrée, qui envoie le formulaire même si le clavier cache le bouton."""
    toucher(champ)
    adb("shell", "input", "text", texte)
    time.sleep(1)


def sauvegarde_protegee():
    """Le chiffrement vient du moteur web du téléphone : c'est ici qu'on sait s'il marche."""
    rouvrir("Réglages")
    tout_en_bas()
    toucher("Faire une sauvegarde")
    toucher("Protéger par un mot de passe")
    ecrire("Mot de passe", "essai-de-phrase")
    au_dessus_du_clavier("Mot de passe")
    capturer("12-protegee")
    adb("shell", "input", "keyevent", "ENTER")
    ailleurs()
    adb("shell", "input", "keyevent", "BACK")
    fichier = next(f for f in fichiers_en_cache() if f.endswith("-protegee.json"))
    contenu = adb("shell", "cat", fichier)
    assert '"lubie-protegee"' in contenu and "Alix" not in contenu, "le fichier protégé se lit"
    adb("shell", "cp", fichier, "/sdcard/Download/lubie-fermee.json")
    adb("shell", "content", "call", "--method", "scan_volume", "--uri", "content://media", "--arg", "external_primary")
    dire("La sauvegarde protégée ne se lit pas")


def reprise_protegee():
    """Après « Tout effacer » : le carnet ne peut venir que du fichier protégé."""
    rouvrir("Réglages")
    absent("Alix")
    tout_en_bas()
    toucher("Reprendre une sauvegarde")
    choisir_le_fichier("lubie-fermee.json")
    ecrire("Son mot de passe", "faux-mot")
    adb("shell", "input", "keyevent", "ENTER")
    attendre("Ça ne s'ouvre pas")
    toucher("Son mot de passe")
    adb("shell", "input", "keyevent", "MOVE_END")
    for _ in range(12):
        adb("shell", "input", "keyevent", "DEL")
    adb("shell", "input", "text", "essai-de-phrase")
    time.sleep(2)  # Le bouton, éteint tant que le champ est vide, doit s'être rallumé : Entrée ne passe pas sans lui.
    adb("shell", "input", "keyevent", "ENTER")
    time.sleep(4)
    tout_en_haut()
    attendre("Alix")
    capturer("13-reprise-protegee")
    dire("La sauvegarde protégée se rouvre avec son mot de passe, et pas avec un autre")


def tout_effacer():
    rouvrir("Réglages")
    tout_en_bas()
    toucher("Tout effacer")
    attendre("Garder mes données")
    x, y = [(x, y) for t, x, y in ecran() if t == "Tout effacer"][-1]
    adb("shell", "input", "tap", str(x), str(y))
    attendre("Tout est effacé")
    assert not fichiers_en_cache(), f"des fichiers restent après l'effacement : {fichiers_en_cache()}"
    dire("Tout effacer n'oublie pas les fichiers partagés")


def fichiers_en_cache():
    """L'appli publiée n'ouvre pas son dossier ; sur un simulateur, l'administrateur le peut."""
    adb("root")
    adb("wait-for-device")
    return [f for f in adb("shell", f"find /data/data/{APPLI}/cache -name 'lubie-*'").split() if f]


def ailleurs():
    """Attend que le menu de partage d'Android soit devant."""
    for _ in range(10):
        time.sleep(1)
        if APPLI not in adb("shell", "dumpsys", "window").split("mCurrentFocus")[1].splitlines()[0]:
            return
    raise AssertionError("le menu de partage ne s'est pas ouvert")


try:
    # Un programme du simulateur qui cale poserait sa fenêtre par-dessus Lubie ; un changement de thème chasse celles déjà là.
    adb("shell", "settings", "put", "global", "hide_error_dialogs", "1")
    adb("shell", "cmd", "uimode", "night", "yes")
    adb("shell", "cmd", "uimode", "night", "no")
    if precedente:
        adb("install", "-r", precedente)
        lancer()
        attendre("Comment ça va ?", 90)
        toucher("Piocher des idées")
        toucher("Marcher sans but")
        toucher("Ajouter 1 idée")
        toucher("Pas terrible")
        icone, avant = activite(), serie()
        adb("install", "-r", apk)
        assert activite() == icone, f"l'icône de l'écran d'accueil disparaîtrait : {icone} devient {activite()}"
        lancer()
        attendre("Comment ça va ?", 60)
        toucher("Envies")
        attendre("Marcher sans but")
        toucher("Bilan")
        toucher("Ouvrir le journal")
        attendre("Pas terrible")
        toucher("Maintenant")
        tout_en_bas()
        # Une simple correction ne s'annonce pas.
        if serie() != avant:
            attendre("Lubie a changé")
        else:
            absent("Lubie a changé")
        capturer("0-a-change")
        dire("La mise à jour garde le carnet de la version précédente, et ne dit ce qui change que s'il y a du nouveau")
        adb("uninstall", APPLI)

    adb("install", "-r", apk)
    adb("logcat", "-c")
    lancer()
    attendre("Comment ça va ?", 90)
    capturer("1-premier-lancement")
    dire("L'appli s'ouvre")

    toucher("Piocher des idées")
    toucher("Marcher sans but")
    toucher("Ajouter 1 idée")
    toucher("Pas terrible")
    toucher("Correcte")
    capturer("2-humeur")
    dire("Une idée choisie, une humeur notée")

    toucher("Envies")
    toucher("Marcher sans but")
    attendre("Modifier l'envie")
    capturer("3-feuille")
    adb("shell", "input", "keyevent", "BACK")
    time.sleep(1)
    absent("Modifier l'envie")
    attendre("Marcher sans but")
    dire("Le bouton retour ferme la feuille, pas l'appli")

    adb("shell", "am", "force-stop", APPLI)
    lancer()
    attendre("Comment ça va ?", 60)
    toucher("Envies")
    attendre("Marcher sans but")
    dire("Après un arrêt brutal, l'envie est toujours là")

    for _ in range(4):
        absent("Moi")  # Le nom du profil ne s'affiche en tête que s'il y en a plusieurs.
        adb("shell", "pm", "clear", APPLI)
        lancer()
        attendre("Comment ça va ?", 60)
        toucher("Envies")
        toucher("Piocher des idées")
        toucher("Marcher sans but")
        toucher("Ajouter 1 idée")
        adb("shell", "am", "force-stop", APPLI)
        lancer()
        attendre("Comment ça va ?", 60)
        toucher("Envies")
        attendre("Marcher sans but")
    absent("Moi")
    dire("Quatre autres premiers lancements, toujours un seul profil")

    adb("shell", "cmd", "uimode", "night", "yes")
    time.sleep(3)
    capturer("4-sombre")
    attendre("Marcher sans but")

    toucher("Réglages")
    capturer("5-reglages")
    tout_en_bas()
    toucher("Faire une sauvegarde")
    toucher("Créer le fichier")
    ailleurs()
    capturer("6-partage")
    dire("La sauvegarde se partage")
    adb("shell", "input", "keyevent", "BACK")
    adb("shell", "cmd", "uimode", "night", "no")

    # L'échec de l'un n'empêche pas de voir les suivants.
    rates = []
    for essai in [partage_recu, raccourcis_de_l_icone, ecran_recree, reprise, soleils_de_l_accueil, hors_ligne, journal_emporte, limite_et_liste, clavier, sauvegarde_protegee, tout_effacer, reprise_protegee, *([toute_seule] if ancienne else [])]:
        try:
            essai()
        except Exception as e:
            capturer(f"echec-{essai.__name__}")
            rates.append(f"{essai.__name__} : {e}")
    assert not rates, "\n".join(rates)
except BaseException:
    capturer("echec")
    raise
finally:
    journal = adb("logcat", "-d")
    (captures / "journal.txt").write_text(journal, encoding="utf-8")

# Un plantage d'un autre programme du simulateur ne compte pas.
assert f"Process: {APPLI}" not in journal, "l'appli a planté, voir journal.txt"
dire("Tout a marché")
