# Lubie

La bonne idée au bon moment. Tu notes tes envies quand elles passent, tu dis comment tu vas, et Lubie ressort celles qui collent à ton énergie et au temps que tu as.

**[Ouvrir Lubie dans le navigateur](https://oceryon.github.io/Lubie/)** ou **[télécharger l'appli Android](https://github.com/Oceryon/Lubie/releases/latest)**

![Quatre écrans : l'humeur, les suggestions, les activités et le bilan](docs/apercu.png)

Une lubie, c'est une envie qui prend d'un coup. Autant la noter.

Jusqu'à la version 1.1.0, l'appli s'appelait Thymos.

## Ce que ça fait

- **Maintenant** : tu places le soleil à la hauteur de ton humeur, tu dis ton énergie et ton temps. Trois idées sortent de ta réserve, avec la raison de chacune quand il y en a une. Tu peux dire aussi ce qui joue : sommeil, travail, amis...
- **Envies** : la réserve. Un nom suffit ; durée, effort, lieu, compagnie, budget, moment de la journée, date limite et premier pas se précisent si tu veux. Une liste tenue ailleurs se colle d'un coup.
- **Activités** : ce que tu prévois, ce que tu fais, et ce que ça t'a fait.
- **Bilan** : la période en quelques phrases, la courbe de ton humeur, ce qui pèse et ce qui porte, les activités qui la font monter ou descendre, ta semaine type, les envies qui dorment. De là s'ouvre le **journal**, où tout se relit, se cherche, se corrige et s'emporte en fichier texte.

Sur Android, cinq soleils se posent sur l'écran d'accueil : un appui note ton humeur.

Un texte ou un lien partagé depuis une autre appli devient une envie (Android, et version web installée avec Chrome ou Edge). Les changements de chaque version sont dans [`NOUVEAUTES.md`](NOUVEAUTES.md).

Pas de notifications, pas de séries de jours à ne pas casser, pas de compte.

## Tes données

Elles restent sur ton appareil. Lubie n'a pas de serveur et n'envoie rien de ton carnet, à personne. La version web ne peut joindre que l'adresse d'où elle vient. L'appli Android n'a accès à Internet que pour ses mises à jour : elle demande à GitHub le numéro de la dernière version, et la télécharge. GitHub voit alors ton adresse IP, comme tout site que tu visites, et rien d'autre. Un seul fichier du code s'en charge ([`MiseAJour.cs`](src/Lubie.Coeur/MiseAJour.cs)), il ne connaît pas le carnet, et la page qui montre le carnet reste coupée d'Internet. Le réglage « Se mettre à jour toute seule » arrête tout cela.

La contrepartie : personne n'en a de copie. Fais une sauvegarde de temps en temps (Réglages, « Tes données ») ; Lubie te le rappelle à l'écran au bout d'un mois. Le fichier contient tous les profils ; il est lisible, sauf si tu le protèges par un mot de passe (AES-GCM 256, clé tirée du mot de passe par PBKDF2). Perdu, ce mot de passe ne se retrouve pas. La version web et l'appli Android ne se parlent pas ; la sauvegarde permet de passer de l'une à l'autre.

Plusieurs profils peuvent cohabiter sur un appareil, mais ils ne sont pas verrouillés : qui tient l'appareil peut tous les ouvrir.

## Installer

- **iPhone** : ouvre [la version web](https://oceryon.github.io/Lubie/) dans Safari, puis Partager, « Sur l'écran d'accueil ». Sans cela, Safari peut effacer les données d'un site resté sept jours sans visite.
- **Android** : dans ton navigateur, télécharge le fichier `.apk` de la [dernière version](https://github.com/Oceryon/Lubie/releases/latest) et ouvre-le. Android demandera d'autoriser l'installation depuis ce navigateur. Un lien touché dans une autre application s'ouvre parfois dans son navigateur intégré, où le téléchargement peut rester bloqué à la fin : copie alors l'adresse dans ton navigateur, ouvert à part. Il faut Android 8 ou plus récent. Ensuite, Lubie se met à jour toute seule quand tu ne t'en sers pas : Android demande ton accord une fois (« Autoriser cette source »), ou à chaque version avant Android 12.
- **Ordinateur** : la version web s'installe depuis la barre d'adresse de Chrome ou d'Edge.

Une fois ouverte, la version web marche sans réseau.

## Comment les idées sont choisies

Des règles, pas d'intelligence artificielle, toutes dans [`Moteur.cs`](src/Lubie.Coeur/Moteur.cs). Une envie est écartée si elle ne tient pas dans ton temps, si elle demande bien plus d'énergie que tu n'en as, ou si elle ne va pas avec le lieu, la compagnie, le budget ou l'heure. Les autres sont classées selon ton élan, l'attente, la date limite, et ce qu'elles t'ont fait les fois précédentes.

Lubie ne dit qu'une activité te réussit qu'après trois relevés d'humeur avant et après. C'est un indice, pas une preuve, et ce n'est pas un outil médical. En cas de détresse, en France, le [3114](https://3114.fr) répond jour et nuit.

## Compiler

Avec le SDK .NET 10 :

```powershell
dotnet test tests/Lubie.Tests
dotnet run --project src/Lubie.Web
```

L'appli Android se compile chez GitHub ([`android.yml`](.github/workflows/android.yml)), qui s'en sert ensuite sur un téléphone simulé. L'organisation du code et la suite prévue sont dans [`docs/architecture.md`](docs/architecture.md).

## Licence

[GPL 3 ou ultérieure](LICENSE). Code écrit avec Claude. Titres en [Bricolage Grotesque](https://github.com/ateliertriay/bricolage), sous licence OFL.
