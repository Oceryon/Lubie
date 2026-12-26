# Architecture

| Projet | Rôle |
|---|---|
| `src/Lubie.Coeur` | Données, choix des suggestions, bilan, sauvegarde. Aucune dépendance. |
| `src/Lubie.Ecrans` | Tous les écrans (composants Razor), l'habillage, le script. |
| `src/Lubie.Web` | L'hôte navigateur (Blazor WebAssembly). Range les données dans IndexedDB. |
| `src/Lubie.Android` | L'hôte Android (.NET MAUI). Range les données dans SQLite. Hors de `Lubie.slnx`, car il demande les outils d'Android. |
| `tests/Lubie.Tests` | Essais du cœur. |

Un hôte fournit deux choses : un `IStockage` (où dorment les données) et un `IAppareil` (comment remettre un fichier, comment suivre le thème). Tout le reste est commun.

## Les données

Chaque fiche (profil, envie, activité, humeur) porte un identifiant unique, sa date de modification et une marque de suppression. Une fiche supprimée garde sa marque mais perd son contenu. C'est ce qui permet de fusionner deux carnets sans serveur : fiche par fiche, la modification la plus récente l'emporte, et une suppression n'est pas annulée par une vieille copie.

Le stockage ne connaît que des lignes `(genre, id, json)`. Ajouter un champ ne demande donc pas de migration : un champ absent prend sa valeur par défaut, à condition d'être déclaré en `set` et non en `init` (un essai le vérifie).

À l'ouverture, un navigateur passe toutes les fiches en un seul JSON (`LireEnBloc`), ce qui évite des milliers d'allers-retours. Si une seule ne se lit pas, le carnet se relit ligne par ligne et ne perd qu'elle.

Le chiffrement d'une sauvegarde se fait dans `lubie.js`, avec ce que tout navigateur fournit : .NET ne sait pas chiffrer dans un navigateur, et le même code sert ainsi sur Android.

## Ce qui vient de l'extérieur

Un texte partagé ou un raccourci de l'icône devient une adresse de l'appli : `envies#nouvelle`, `envies#recue?sujet=...&texte=...`, `journal`, `humeur-1` à `humeur-5` (les soleils de l'écran d'accueil, `Soleils.cs`). Sur Android, `MainActivity` la dépose dans `Demandes`, et le cadre s'y rend quand le carnet est ouvert. Sur le web, c'est le mode hors ligne (`service-worker.published.js`) qui lit le partage. Le texte passe après un dièse : cette partie d'une adresse n'est jamais envoyée au site.

## Les mises à jour sur Android

`MiseAJour.cs`, dans le cœur, est le seul code qui va sur Internet. Il ne reçoit qu'un numéro de version et un dossier, jamais le carnet. Il lit l'adresse vers laquelle renvoie `releases/latest` (le guichet pour programmes de GitHub se ferme après soixante demandes par heure et par adresse), prend l'APK et son empreinte, et ne garde le fichier que si les deux s'accordent. Chaque renvoi est vérifié : GitHub ou son hébergement de fichiers, en HTTPS, rien d'autre.

`Platforms/Android/MiseAJour.cs` fait le reste : Android réveille Lubie une fois par jour en Wi-Fi (`Reveil`), ou quelques minutes après qu'on l'a quittée si une version est prête. Elle ne se remplace ni sous les yeux de la personne, ni pendant qu'une feuille est ouverte ou qu'un mot s'écrit. Android vérifie que la signature est la même. S'il veut une confirmation et que personne ne regarde, un bouton l'attend à l'ouverture suivante.

Trois barrières gardent la promesse « Internet pour les mises à jour seulement » : la page du carnet a `BlockNetworkLoads`, `reseau.xml` ne fait confiance qu'à GitHub, et la compilation échoue si une permission s'ajoute, si un autre fichier va sur Internet ou si celui-ci parle du carnet.

Ne jamais changer les noms `io.github.oceryon.thymos.MiseAJour` et `.Installation` : une demande déjà programmée viserait un composant disparu.

## La suite : le partage

La reprise d'une sauvegarde fait déjà la fusion. Il manque, pour un usage à plusieurs :

1. un transport entre appareils, chiffré de bout en bout ;
2. une visibilité par envie : privée, partagée, ou secrète jusqu'à ce qu'un autre ait la même ;
3. des suggestions qui tiennent compte de plusieurs profils à la fois.

Les humeurs resteront privées par défaut.

## Publier une version

1. Monter `<Version>` dans `Directory.Build.props` et écrire la section correspondante de `NOUVEAUTES.md`. L'appli la montre une fois après la mise à jour, avec celles de la même série (1.5.0 et 1.5.1), sauf quand seul le dernier chiffre change : une correction ne s'annonce pas. Un essai vérifie que la section existe.
2. Fusionner sur `main` : la version web part en ligne.
3. Poser l'étiquette `v1.2.3` correspondante : GitHub compile, essaie et publie l'appli Android.

La clé de signature est dans les secrets du dépôt (`CLE_ANDROID`, `CLE_ANDROID_MOT_DE_PASSE`). La perdre empêcherait de mettre à jour les applis installées.

## Outils

- `outils/publier-web.py` : prépare le site.
- `outils/demonstration.py` : écrit un carnet d'exemple.
- `outils/captures.mjs` : se sert des écrans, les photographie et vérifie le mode hors ligne. Ses cinq parties peuvent tourner en même temps.
- `outils/essai-android.py` : se sert de l'appli sur un Android branché ou simulé, mise à jour depuis la version précédente et mise à jour automatique comprises. Il efface les données de Lubie : pas sur un téléphone où l'on s'en sert.
- `outils/icones.py` : dessine les icônes web.

## Les restes de l'ancien nom

Jusqu'à la 1.1.0, l'appli s'appelait Thymos. Ce nom reste là où le changer perdrait quelque chose : l'identifiant Android et l'alias de la clé de signature (les mises à jour), `thymos.db` et la base IndexedDB (le carnet), le champ `format` des sauvegardes, le nom interne de `MainActivity` (l'icône posée sur l'écran d'accueil).
