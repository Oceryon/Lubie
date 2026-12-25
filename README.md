# Thymos

La bonne idée au bon moment. Tu notes tes envies quand elles passent, tu dis comment tu vas, et Thymos ressort celles qui collent à ton énergie et au temps que tu as.

**[Ouvrir Thymos dans le navigateur](https://oceryon.github.io/Thymos/)** ou **[télécharger l'appli Android](https://github.com/Oceryon/Thymos/releases/latest)**

![Quatre écrans : l'humeur, les suggestions, les activités et le bilan](docs/apercu.png)

Chez Homère, le *thymos* est le siège des humeurs et des élans, ce qui pousse à agir.

## Ce que ça fait

- **Maintenant** : tu places le soleil à la hauteur de ton humeur, tu dis ton énergie et ton temps. Trois idées sortent de ta réserve, avec la raison de chacune quand il y en a une.
- **Envies** : la réserve. Un nom suffit ; durée, effort, lieu, compagnie et budget se précisent si tu veux.
- **Activités** : ce que tu prévois, ce que tu fais, et ce que ça t'a fait.
- **Bilan** : la courbe de ton humeur, les activités qui la font monter ou descendre, les envies qui dorment. De là s'ouvre le **journal**, où tout se relit et se corrige.

Un texte ou un lien partagé depuis une autre appli devient une envie (Android, et version web installée avec Chrome ou Edge). Les changements de chaque version sont dans [`NOUVEAUTES.md`](NOUVEAUTES.md).

Pas de notifications, pas de séries de jours à ne pas casser, pas de compte.

## Tes données

Elles restent sur ton appareil. Thymos n'a pas de serveur et n'envoie rien : l'appli Android ne demande même pas l'accès à Internet, et la version web ne peut joindre que l'adresse d'où elle vient.

La contrepartie : personne n'en a de copie. Fais une sauvegarde de temps en temps (Réglages, « Tes données ») ; Thymos te le rappelle à l'écran au bout d'un mois. Le fichier est lisible, non chiffré, et contient tous les profils. La version web et l'appli Android ne se parlent pas ; la sauvegarde permet de passer de l'une à l'autre.

Plusieurs profils peuvent cohabiter sur un appareil, mais ils ne sont pas verrouillés : qui tient l'appareil peut tous les ouvrir.

## Installer

- **iPhone** : ouvre [la version web](https://oceryon.github.io/Thymos/) dans Safari, puis Partager, « Sur l'écran d'accueil ». Sans cela, Safari peut effacer les données d'un site resté sept jours sans visite.
- **Android** : télécharge le fichier `.apk` de la [dernière version](https://github.com/Oceryon/Thymos/releases/latest) et ouvre-le. Android demandera d'autoriser l'installation depuis le navigateur. Il faut Android 8 ou plus récent.
- **Ordinateur** : la version web s'installe depuis la barre d'adresse de Chrome ou d'Edge.

Une fois ouverte, la version web marche sans réseau.

## Comment les idées sont choisies

Des règles, pas d'intelligence artificielle, toutes dans [`Moteur.cs`](src/Thymos.Coeur/Moteur.cs). Une envie est écartée si elle ne tient pas dans ton temps, si elle demande bien plus d'énergie que tu n'en as, ou si elle ne va pas avec le lieu, la compagnie ou le budget. Les autres sont classées selon ton élan, l'attente, et ce qu'elles t'ont fait les fois précédentes.

Thymos ne dit qu'une activité te réussit qu'après trois relevés d'humeur avant et après. C'est un indice, pas une preuve, et ce n'est pas un outil médical. En cas de détresse, en France, le [3114](https://3114.fr) répond jour et nuit.

## Compiler

Avec le SDK .NET 10 :

```powershell
dotnet test tests/Thymos.Tests
dotnet run --project src/Thymos.Web
```

L'appli Android se compile chez GitHub ([`android.yml`](.github/workflows/android.yml)), qui s'en sert ensuite sur un téléphone simulé. L'organisation du code et la suite prévue sont dans [`docs/architecture.md`](docs/architecture.md).

## Licence

[GPL 3 ou ultérieure](LICENSE). Code écrit avec Claude. Titres en [Bricolage Grotesque](https://github.com/ateliertriay/bricolage), sous licence OFL.
