"""Se sert de Lubie sur un Android branché ou simulé, comme le ferait quelqu'un.

    python outils/essai-android.py Lubie.apk dossier-des-captures [version-precedente.apk]

ATTENTION : il efface les données de Lubie sur l'appareil. À lancer sur un simulateur.
Avec la version précédente, il vérifie d'abord que la mise à jour garde le carnet.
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


def haut_du_clavier():
    """Où commence le clavier, ou rien s'il est fermé."""
    m = re.search(r"type=ime frame=\[-?\d+,(\d+)\]\[\d+,\d+\] visible=true", adb("shell", "dumpsys", "window"))
    return int(m.group(1)) if m else None


def au_dessus_du_clavier(*textes):
    for _ in range(10):
        if haut_du_clavier():
            break
        time.sleep(1)
    time.sleep(1)
    haut = haut_du_clavier()
    assert haut, "le clavier ne s'est pas ouvert"
    for texte in textes:
        _, y = attendre(texte, 5)
        assert y < haut, f"« {texte} » est sous le clavier : {y}, qui commence à {haut}"


def clavier():
    """Le champ où l'on écrit et le bouton qui enregistre doivent rester visibles."""
    rouvrir("Envies")
    toucher("Coller une liste") if any(t == "Coller une liste" for t, _, _ in ecran()) else (tout_en_bas(), toucher("Coller une liste"))
    toucher("Ta liste")
    au_dessus_du_clavier("Ta liste", "Ajouter à ma réserve")
    capturer("14-clavier")
    adb("shell", "input", "keyevent", "BACK")
    time.sleep(2)
    assert not haut_du_clavier(), "le clavier devrait s'être fermé"
    _, y = attendre("Ajouter à ma réserve")
    assert y > 1800, f"la feuille n'est pas redescendue : {y}"
    capturer("15-clavier-ferme")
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
    if precedente:
        adb("install", "-r", precedente)
        lancer()
        attendre("Comment ça va ?", 90)
        toucher("Piocher des idées")
        toucher("Marcher sans but")
        toucher("Ajouter 1 idée")
        toucher("Pas terrible")
        icone = activite()
        adb("install", "-r", apk)
        assert activite() == icone, f"l'icône de l'écran d'accueil disparaîtrait : {icone} devient {activite()}"
        lancer()
        attendre("Comment ça va ?", 60)
        toucher("Envies")
        attendre("Marcher sans but")
        toucher("Bilan")
        toucher("Ouvrir le journal")
        attendre("Pas terrible")
        dire("La mise à jour garde le carnet de la version précédente")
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
    for essai in (partage_recu, raccourcis_de_l_icone, reprise, journal_emporte, limite_et_liste, clavier, sauvegarde_protegee, tout_effacer, reprise_protegee):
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
