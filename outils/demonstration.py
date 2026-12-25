"""Écrit une sauvegarde d'exemple, inventée de bout en bout, pour les captures et les essais à la main.

    python outils/demonstration.py demo.json
"""
import json
import random
import sys
from datetime import datetime, timedelta, timezone

alea = random.Random(7)
maintenant = datetime.now(timezone.utc).replace(microsecond=0)
aujourdhui = maintenant.astimezone().date()  # Le jour d'ici : peu après minuit, celui de Greenwich est encore la veille.
PROFIL = "demo-profil"


def date(d):
    return d.isoformat()


def fiche(id, quand, **reste):
    return {"id": id, "creeLe": date(quand), "modifieLe": date(quand), "supprimee": False, "profilId": PROFIL, **reste}


# titre, genre, minutes, effort, ardeur, lieu, effet sur l'humeur, jours d'attente
ENVIES = [
    ("Marcher le long du canal", "Bouger", 60, 1, 2, "Dehors", 1.2, 60),
    ("Jouer de la guitare", "Creer", 30, 1, 3, "Maison", .9, 60),
    ("Appeler Sami", "VoirDuMonde", 30, 1, 2, "PeuImporte", .6, 60),
    ("Trier les papiers", "ChezSoi", 60, 2, 1, "Maison", -.5, 60),
    ("Voir l'expo photo", "Decouvrir", 120, 2, 3, "Dehors", None, 33),
    ("Essayer l'escalade", "Bouger", 120, 3, 2, "Dehors", None, 47),
    ("Lire le roman offert à Noël", "SeReposer", 30, 1, 2, "PeuImporte", None, 25),
    ("Cuisiner un plat jamais essayé", "Creer", 120, 2, 2, "Maison", None, 4),
    ("Voir les illuminations", "Decouvrir", 60, 1, 2, "Dehors", None, 20),
]
JOURS_LIMITES = {titre: (aujourdhui + timedelta(days=jours)).isoformat() for titre, jours in (("Voir l'expo photo", 6), ("Voir les illuminations", -4))}
MOTS = ["Mal dormi.", "Bonne nouvelle au téléphone.", "Journée longue, mais le soir était doux.", "Rien de spécial."]
envies, activites, humeurs = [], [], []
for i, (titre, genre, minutes, effort, ardeur, lieu, effet, attente) in enumerate(ENVIES):
    envies.append(fiche(f"demo-envie-{i}", maintenant - timedelta(days=attente), titre=titre, categorie=genre,
                        minutes=minutes, effort=effort, ardeur=ardeur, lieu=lieu,
                        note="Horaires sur https://exemple.fr/expo." if titre == "Voir l'expo photo" else "",
                        jusquAu=JOURS_LIMITES.get(titre), reports=3 if titre == "Lire le roman offert à Noël" else 0,
                        premierPas="Appeler la salle" if titre == "Essayer l'escalade" else "",
                        creneau="Soir" if titre.startswith("Cuisiner") else "PeuImporte", rythme=7 if titre.startswith("Marcher") else None))

# Un hasard à part : le reste du carnet d'exemple ne change pas quand on y ajoute quelque chose.
causes = random.Random(3)
BASSES, HAUTES = ["Sommeil", "Travail", "Argent"], ["Amis", "Famille", "Meteo"]
niveau = 3.0
for jour in range(45, 0, -1):
    if alea.random() < .18:
        continue
    quand = maintenant - timedelta(days=jour, hours=alea.uniform(0, 3))
    niveau = min(4.6, max(1.6, niveau + alea.gauss(.04, .7)))
    avant = round(niveau)
    humeurs.append(fiche(f"demo-humeur-{jour}", quand, le=date(quand), niveau=avant, energie=alea.randint(1, 3),
                          note=alea.choice(MOTS) if alea.random() < .3 else "",
                          causes=", ".join(sorted({causes.choice(BASSES if avant <= 2 else HAUTES), causes.choice(BASSES + HAUTES)})) if causes.random() < .7 else "Aucune"))
    if alea.random() < .5:
        i = alea.randrange(4)
        apres = min(5, max(1, round(avant + ENVIES[i][6] + alea.gauss(0, .4))))
        fin = quand + timedelta(hours=1)
        activites.append(fiche(f"demo-activite-{jour}", fin, envieId=f"demo-envie-{i}", titre=ENVIES[i][0], categorie=ENVIES[i][1],
                               etat="Faite", finLe=date(fin), humeurAvant=avant, humeurApres=apres))
        humeurs.append(fiche(f"demo-apres-{jour}", fin, le=date(fin), niveau=apres, activiteId=f"demo-activite-{jour}"))

demain = (aujourdhui + timedelta(days=1)).isoformat()
activites.append(fiche("demo-prevue", maintenant, envieId="demo-envie-7", titre=ENVIES[7][0], categorie="Creer", etat="Prevue", prevueLe=demain))
profil = {"id": PROFIL, "nom": "Alix", "creeLe": date(maintenant - timedelta(days=60)), "modifieLe": date(maintenant), "supprimee": False}
# Une sauvegarde qui se dit vieille de quarante jours, pour que le rappel se montre.
with open(sys.argv[1], "w", encoding="utf-8") as sortie:
    json.dump({"format": "thymos", "version": 1, "exporteLe": date(maintenant - timedelta(days=40)), "profils": [profil],
               "envies": envies, "activites": activites, "humeurs": humeurs}, sortie, ensure_ascii=False, indent=1)
