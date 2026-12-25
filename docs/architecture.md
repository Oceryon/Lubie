# Architecture

| Projet | Rôle |
|---|---|
| `src/Thymos.Coeur` | Données, choix des suggestions, bilan, sauvegarde. Aucune dépendance. |
| `src/Thymos.Ecrans` | Tous les écrans (composants Razor), l'habillage, le script. |
| `src/Thymos.Web` | L'hôte navigateur (Blazor WebAssembly). Range les données dans IndexedDB. |
| `src/Thymos.Android` | L'hôte Android (.NET MAUI). Range les données dans SQLite. Hors de `Thymos.slnx`, car il demande les outils d'Android. |
| `tests/Thymos.Tests` | Essais du cœur. |

Un hôte fournit deux choses : un `IStockage` (où dorment les données) et un `IAppareil` (comment remettre un fichier, comment suivre le thème). Tout le reste est commun.

## Les données

Chaque fiche (profil, envie, activité, humeur) porte un identifiant unique, sa date de modification et une marque de suppression. Une fiche supprimée garde sa marque mais perd son contenu. C'est ce qui permet de fusionner deux carnets sans serveur : fiche par fiche, la modification la plus récente l'emporte, et une suppression n'est pas annulée par une vieille copie.

Le stockage ne connaît que des lignes `(genre, id, json)`. Ajouter un champ ne demande donc pas de migration : un champ absent prend sa valeur par défaut.

## La suite : le partage

La reprise d'une sauvegarde fait déjà la fusion. Il manque, pour un usage à plusieurs :

1. un transport entre appareils, chiffré de bout en bout ;
2. une visibilité par envie : privée, partagée, ou secrète jusqu'à ce qu'un autre ait la même ;
3. des suggestions qui tiennent compte de plusieurs profils à la fois.

Les humeurs resteront privées par défaut.

## Publier une version

1. Monter `<Version>` dans `Directory.Build.props`.
2. Fusionner sur `main` : la version web part en ligne.
3. Poser l'étiquette `v1.2.3` correspondante : GitHub compile, essaie et publie l'appli Android.

La clé de signature est dans les secrets du dépôt (`CLE_ANDROID`, `CLE_ANDROID_MOT_DE_PASSE`). La perdre empêcherait de mettre à jour les applis installées.

## Outils

- `outils/publier-web.py` : prépare le site.
- `outils/demonstration.py` : écrit un carnet d'exemple.
- `outils/captures.mjs` : photographie les écrans et vérifie le mode hors ligne.
- `outils/essai-android.py` : se sert de l'appli sur un Android branché ou simulé.
- `outils/icones.py` : dessine les icônes web.
