"""Se sert de Thymos sur un Android branché ou simulé, comme le ferait quelqu'un.

    python outils/essai-android.py Thymos.apk dossier-des-captures
"""
import re
import subprocess
import sys
import time
import xml.etree.ElementTree as ET
from pathlib import Path

APPLI = "io.github.oceryon.thymos"
apk, captures = sys.argv[1], Path(sys.argv[2])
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
    adb("shell", "am", "start", "-W", "-n", adb("shell", "cmd", "package", "resolve-activity", "--brief", APPLI).split()[-1])


def dire(texte):
    print(texte, flush=True)


try:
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
    adb("shell", "input", "swipe", "500", "1500", "500", "700", "400")
    toucher("Faire une sauvegarde")
    time.sleep(3)
    capturer("6-partage")
    assert APPLI not in adb("shell", "dumpsys", "window").split("mCurrentFocus")[1].splitlines()[0], "le menu de partage ne s'est pas ouvert"
    dire("La sauvegarde se partage")
except BaseException:
    capturer("echec")
    raise
finally:
    journal = adb("logcat", "-d")
    (captures / "journal.txt").write_text(journal, encoding="utf-8")

# Un plantage d'un autre programme du simulateur ne compte pas.
assert f"Process: {APPLI}" not in journal, "l'appli a planté, voir journal.txt"
assert "depends on provider com.google" not in "".join(l for l in journal.splitlines() if APPLI in l), "l'appli dépend encore des services Google"
dire("Tout a marché")
