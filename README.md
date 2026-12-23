<a href="https://wantre.github.io/survolt/"><img src="site/public/images/partage.jpg" alt="Survolt : le nom de l'appli devant une planète qui s'éclaire"></a>

**Ton PC donne tout à ce que tu fais maintenant. Et chaque gain est mesuré, pas promis.**

Survolt est un logiciel Windows gratuit, qui s'installe en un clic et se met à jour tout seul. Son pilote automatique regarde ce que tu fais chaque seconde et écarte ce qui te gêne : dans un jeu, sur le web ou quand le PC sature.

### [Visiter le site](https://wantre.github.io/survolt/) &nbsp; [Télécharger Survolt.exe](https://github.com/Wantre/survolt/releases/latest/download/Survolt.exe) &nbsp; [English](README.en.md)

## En images

| | |
|---|---|
| ![Accueil : l'état du PC en un mot](site/public/images/accueil-1720.webp) | ![Jeux : FPS réels et ce qui les bloque](site/public/images/jeux-1720.webp) |
| ![Renaissance : le PC remis à neuf sans l'éteindre](site/public/images/renaissance-1720.webp) | ![Systèmes : la démonstration de Mirage](site/public/images/systemes-1720.webp) |
| ![Diagnostic : douze domaines notés sur 100](site/public/images/sante-1720.webp) | ![Gains : avant et après, mesurés](site/public/images/gains-1720.webp) |

Les programmes, les jeux et les chiffres de ces images sont des exemples.

## Installer

1. [Télécharge Survolt.exe](https://github.com/Wantre/survolt/releases/latest/download/Survolt.exe). Le même fichier sert à l'installer et à le lancer.
2. Ouvre-le. Windows peut afficher « Windows a protégé votre ordinateur », parce que le fichier n'a pas de signature payante. Compare d'abord son empreinte à celle de la [page de la version](https://github.com/Wantre/survolt/releases/latest) :
   ```powershell
   Get-FileHash .\Survolt.exe
   ```
   Si elle est identique, choisis « Informations complémentaires », puis « Exécuter quand même ».
3. Clique sur « Installer ». À sa première ouverture, Survolt examine ton PC, le chronomètre, pose les réglages par étapes et chronomètre encore. Ce qui ralentit est annulé aussitôt.

Tu préfères ne rien installer ? Choisis « M'en servir sans installer » : tout reste alors dans son dossier.

**Droits administrateur.** Ils servent à changer les réglages du système et à lire les FPS. Installé, Survolt les demande une seule fois : une tâche de Windows l'ouvre ensuite avec ses droits, dans ta session seulement. Si tu refuses, le reste fonctionne.

**Mises à jour.** Survolt regarde cette page quatre fois par jour. Il télécharge la nouvelle version, compare son empreinte à celle publiée, l'essaie, puis la met en place pendant que tu ne fais rien. Si elle ne démarre pas, l'ancienne revient toute seule. Tout se coupe dans les Réglages.

## Ce qu'il fait

| Écran | À quoi il sert |
|---|---|
| Accueil | L'état du PC en un mot, quatre jauges, ce qu'il y a à régler |
| Renaissance | L'effet d'un redémarrage sans éteindre le PC, avec l'avant et l'après mesurés |
| Systèmes | Les 21 systèmes maison, un levier et une preuve pour chacun quand elle est possible |
| Jeux | Steam, Epic, GOG, Xbox, Riot, Roblox et Minecraft détectés, FPS réels, boost par jeu, preuve du gain en pleine partie |
| Optimisations | 28 réglages de Windows, avec leur effet, leur contrepartie et un levier pour annuler |
| Applications | Ce qui tourne, ce qui se lance avec Windows, tes règles par programme |
| Internet | Navigateurs, DNS, temps d'ouverture des pages |
| Fichiers | Recherche instantanée, nettoyage, 100 plus gros fichiers |
| Diagnostic | Douze domaines notés sur 100, réglages posés par étapes et chronométrés, boîte noire des 30 derniers jours, six réparations |
| Gains | Avant et après, PC surchargé, en jeu |

Raccourcis : `Ctrl + Alt + S` affiche ou cache Survolt, `Ctrl + Alt + F` montre les FPS par-dessus le jeu, `Ctrl + Alt + M` allume ou coupe Mirage, `Ctrl + F` cherche un fichier.

## Renaissance

Au bout de quelques jours, un PC s'alourdit : l'explorateur garde des restes, des services prennent sans jamais rendre, Windows approche de la limite de mémoire. Renaissance refait tout ça à neuf, tes applis restent ouvertes. Elle refuse de partir si une copie de fichiers est en cours.

Elle répare aussi une panne que Windows ne signale pas : quand le dictionnaire qui décrit les fichiers s'abîme, l'explorateur n'affiche plus la place libre des disques, trie mal les téléchargements, et un dossier ouvert depuis une appli ne s'affiche plus du tout. Normalement, il faut redémarrer. Survolt rend l'ouverture des dossiers tout seul, sans rien fermer, et Renaissance refait le reste.

Le cœur de Windows et les pilotes, eux, ne repartent à neuf qu'avec un vrai redémarrage.

## Les 21 systèmes

| | | |
|---|---|---|
| Puissance | **Aiguillage** | La carte graphique et le disque servent le jeu d'abord |
| | **Tremplin** | Ce que tu ouvres passe devant pendant dix secondes si le PC est chargé |
| | **Boussole** | Chronomètre chaque cœur et range les applis de fond du côté le plus lent |
| | **Chercheur** | Essaie un levier à la fois pendant que tu joues, et ne garde que ce qui est prouvé |
| | **Réserve** | Recopie tes derniers jeux d'un disque lent dans la mémoire libre |
| Mémoire | **Digue** | Agrandit le fichier d'échange avant que Windows refuse de la mémoire |
| | **Marée** | Les applis endormies rendent leur mémoire quand elle se fait rare |
| | **Fusion** | Réunit les morceaux de mémoire identiques pendant tes pauses |
| | **Spectres** | Trouve les programmes et services qui ne referment jamais rien |
| Fluidité | **Métronome** | Les programmes cachés n'accélèrent plus l'horloge de Windows |
| | **Prélude** | Apprend tes habitudes et prépare la prochaine appli |
| Images | **Mirage** | Affiche plus d'images que le jeu n'en calcule, et ta vue suit ta main |
| | **Cadence** | Garde tes écrans à leur fréquence maximale, et peut essayer plus haut avec une carte NVIDIA |
| | **Trêve** | L'entretien de Windows passe derrière le jeu |
| Gardiens | **Sismographe** | Nomme le responsable de chaque micro-blocage |
| | **Écho** | Prévient l'explorateur dès qu'un téléchargement est là |
| | **Vigie** | Annonce quand un disque sera plein, et qui le remplit |
| | **Sonar** | Dit si le lag vient de ton PC, de ta box ou d'Internet |
| | **Souffle** | Voit la carte graphique chauffer un peu plus chaque semaine, avant la panne |
| | **Douane** | Annonce chaque nouveau programme qui se lance avec Windows |
| | **Ronde** | Jette les vieux restes et entretient le SSD pendant ton absence |

Mirage et Cadence changent ce que tu vois, et Ronde supprime de vieux fichiers temporaires : ces trois-là restent coupés tant que tu ne les allumes pas. L'installation te propose Ronde.

## Mirage

Mirage a été refait en entier dans la version 3.2. Il prend les deux dernières vraies images du jeu et tisse celles qui manquent entre elles : il ne devine plus la suite, il relie deux choses vraies. Le monde est donc montré avec un léger retard, environ une image du jeu : 17 millièmes de seconde à 60 images par seconde. Ta vue, elle, n'attend pas : Mirage apprend ta souris et tourne l'image dès que ta main bouge.

Il apprend aussi l'objectif du jeu (grand angle, zoom d'une lunette), pour que rien ne se déforme quand tu tournes la tête. Un éclair, un voile rouge ou une lampe qui s'éteint passent en douceur. L'arme, le viseur et les compteurs restent posés sur l'écran, et un personnage que tu suis du regard reste entier. Là où les deux images ne se ressemblent plus, il montre la vraie image la plus proche au lieu d'un mélange.

`Ctrl + Alt + M` l'allume ou le coupe en pleine partie, pour comparer. S'il coûte des images au jeu, il s'allège, puis se coupe. Garde-le pour les jeux solo : un anti-triche peut refuser un affichage par-dessus.

## Ce qui a été mesuré

Sur un PC fixe à 8 cœurs sous Windows 11, les 22 et 23 décembre 2026 :

| | Sans | Avec |
|---|---|---|
| Puissance pour l'appli utilisée, avec deux programmes gourmands derrière | 2 295 M/s | 5 954 M/s |
| Retard de réaction, même situation | 51 ms | 25 ms |
| Chercher parmi 5,75 millions de fichiers | plus de 24,7 s | 11 ms |
| Un petit jeu de test à côté d'un gros rendu | 199 images/s | 393 images/s |
| Ouvrir un programme sur un PC saturé | 813 ms | 270 ms |
| Relire 7,9 Go d'un jeu rangé sur un disque dur | 105 s | 1,8 s |

- D'un passage à l'autre, le premier écart allait de 2,6 à 3,7 fois. Il est tombé à 1,1 fois quand le PC avait de la marge.
- En fond, Survolt prend environ 0,2 % du processeur et 20 à 60 Mo de mémoire.
- **Mirage** : un petit jeu de test à 60 images par seconde passe à 180 à l'écran. Les à-coups de la vue tombent de 3 points à 0,7, et la vue suit la main avec 19 ms de retard, contre 41 ms pour le jeu seul. Sur l'extrait du site, chaque image affichée colle à 96 % à la vraie, contre 65 % si on répète l'ancienne. Sur quatre scènes très agitées tirées d'un vrai moteur de jeu, la part de l'image où l'on voit un défaut est presque divisée par deux. En 2560 x 1440 sur une RTX 5060, il prend 0,6 ms par image du jeu et 0,5 ms par image ajoutée. Quand le jeu occupe déjà toute la carte graphique, il calcule 4 à 7 % d'images en moins, mais l'écran en montre trois fois plus.
- **Métronome** : aucun écart net dans les deux derniers essais. Le bouton « Prouver » refait la mesure chez toi.
- **Aucun gain de FPS n'est encore prouvé sur un vrai jeu du commerce.** Il dépend du jeu, du PC et de ce qui tourne à côté. « Prouver le gain », sur la fiche d'un jeu, te donne la réponse chez toi.

## Ce qu'il refuse

Couper l'antivirus, les mises à jour ou les protections du processeur. « Nettoyer » le registre. Vider la mémoire en boucle. Installer un pilote maison. Injecter quoi que ce soit dans un jeu.

Chaque valeur d'origine est notée avant d'être changée. « Remettre le PC comme avant », au bas des Optimisations, les rend toutes.

## Vie privée

Aucun compte, aucune publicité, aucune statistique. Survolt se connecte dans trois cas :

- à GitHub, quatre fois par jour, pour savoir si une nouvelle version existe. Un levier coupe ça ;
- à ta box et à un serveur public (1.1.1.1), pour mesurer la connexion pendant un diagnostic, et pendant tes parties si Sonar est allumé ;
- aux sites et aux DNS que tu lui demandes de chronométrer.

Tes réglages et tes mesures restent sur ton PC : dans ton profil Windows (`%LOCALAPPDATA%\Survolt`) s'il est installé, sinon dans `Survolt-donnees`, à côté du programme.

## Limites connues

- Testé en vrai sur un seul PC : fixe, processeur AMD, carte NVIDIA. L'affichage sans carte NVIDIA a été vérifié, mais pas sur une vraie carte AMD ou Intel, ni sur un portable. [Tes retours](https://github.com/Wantre/survolt/issues) sont précieux.
- Mirage 3.2 a été mesuré sur des jeux de test et un vrai moteur de jeu, pas encore sur de vrais jeux du commerce. Le bord d'une arme peut encore s'effilocher un peu pendant un virage rapide, surtout quand le jeu tourne à 30 images par seconde.
- L'essai d'une fréquence d'écran plus haute que celle annoncée n'a pas encore été fait sur un vrai écran. Survolt revient tout seul en arrière au bout de 15 secondes sans réponse.
- L'appli parle seulement français.
- N'utilise pas deux optimiseurs à la fois : ils se défont l'un l'autre.

## Le retirer

Installé : désinstalle-le depuis les applications de Windows. Il propose de remettre tes réglages d'origine et d'effacer ses données.

Sans installation : clique sur « Remettre le PC comme avant », quitte Survolt depuis son icône près de l'horloge, puis supprime son dossier.

## Compiler

Il faut le [SDK .NET 10](https://dotnet.microsoft.com/download). Double-clique sur `Build.bat`, ou sur `Menu.bat` pour lancer aussi les tests.

| Dossier | Contenu |
|---|---|
| `src/Survolt.Core` | Le moteur, sans interface et sans dépendance externe |
| `src/Survolt.App` | L'interface WPF |
| `src/Survolt.Tests` | Les tests. `--logique` garde ceux qui n'ont pas besoin d'un vrai PC |
| `design` | Ce qui dessine les polices, la planète et les affiches d'exemple, et le calcul de Mirage |
| `site` | Le site. `python site/construire.py` le génère dans `site/public` |
| `docs` | Le [plan](docs/PLAN.md) et la [direction artistique](docs/DESIGN.md) |

## Licence

[MIT](LICENSE). `Survolt.exe` contient aussi [.NET](https://github.com/dotnet/runtime) et [WPF](https://github.com/dotnet/wpf) de Microsoft, sous licence MIT. Les noms de produits cités appartiennent à leurs propriétaires ; Survolt n'est lié à aucun d'eux.
