<a href="https://wantre.github.io/survolt/"><img src="site/public/images/partage.jpg" alt="Survolt : le nom de l'appli devant une planète qui s'éclaire"></a>

**Ton PC donne tout à ce que tu fais maintenant. Et chaque gain est mesuré, pas promis.**

Survolt est un logiciel Windows gratuit et portable. Son pilote automatique regarde ce que tu fais chaque seconde et écarte ce qui te gêne : dans un jeu, sur le web ou quand le PC sature.

### [Visiter le site](https://wantre.github.io/survolt/) &nbsp; [Télécharger Survolt.exe](https://github.com/Wantre/survolt/releases/latest/download/Survolt.exe) &nbsp; [English](README.en.md)

## En images

| | |
|---|---|
| ![Accueil : l'état du PC en un mot](site/public/images/accueil-1720.webp) | ![Jeux : FPS réels et ce qui les bloque](site/public/images/jeux-1720.webp) |
| ![Applications : qui prend la puissance](site/public/images/applications-1720.webp) | ![Gains : avant et après, mesurés](site/public/images/gains-1720.webp) |

Les programmes, les jeux et les chiffres de ces images sont des exemples.

## Installer

1. [Télécharge Survolt.exe](https://github.com/Wantre/survolt/releases/latest/download/Survolt.exe) et mets-le dans un dossier à lui : il y range ses données.
2. Ouvre-le. Windows peut afficher « Windows a protégé votre ordinateur », parce que le fichier n'a pas de signature payante. Compare d'abord son empreinte à celle de la [page de la version](https://github.com/Wantre/survolt/releases/latest) :
   ```powershell
   Get-FileHash .\Survolt.exe
   ```
   Si elle est identique, choisis « Informations complémentaires », puis « Exécuter quand même ».
3. Clique sur « Survolter mon PC ». Redémarre, puis va dans Gains et mesure à nouveau : l'écart réel s'affiche.

Windows demande aussi les droits administrateur, pour changer les réglages du système et lire les FPS. Si tu refuses, le reste fonctionne.

## Ce qu'il fait

| Écran | À quoi il sert |
|---|---|
| Accueil | L'état du PC en un mot, quatre jauges, ce qu'il y a à régler |
| Jeux | Steam, Epic, GOG, Xbox, Riot, Roblox et Minecraft détectés, FPS réels, boost par jeu, preuve du gain en pleine partie |
| Optimisations | 28 réglages de Windows, avec leur effet, leur contrepartie et un levier pour annuler |
| Applications | Ce qui tourne, ce qui se lance avec Windows, tes règles par programme |
| Internet | Navigateurs, DNS, temps d'ouverture des pages |
| Fichiers | Recherche instantanée, nettoyage, 100 plus gros fichiers |
| Santé | Ce qui ralentit ou abîme le PC, avec la solution, et six réparations |
| Gains | Avant et après, PC surchargé, en jeu |

Raccourcis : `Ctrl + Alt + S` affiche ou cache Survolt, `Ctrl + Alt + F` montre les FPS par-dessus le jeu, `Ctrl + F` cherche un fichier.

## Ce qui a été mesuré

Sur un PC fixe à 8 cœurs sous Windows 11, le 22 décembre 2026 :

| | Sans | Avec |
|---|---|---|
| Puissance pour l'appli utilisée, avec deux programmes gourmands derrière | 2 295 M/s | 5 954 M/s |
| Retard de réaction, même situation | 51 ms | 25 ms |
| Chercher parmi 5,75 millions de fichiers | plus de 24,7 s | 11 ms |

- D'un passage à l'autre, le premier écart allait de 2,6 à 3,7 fois. Il est tombé à 1,1 fois quand le PC avait de la marge.
- En fond, Survolt prend 0,06 % du processeur et 15 à 39 Mo de mémoire.
- **Aucun gain de FPS n'est encore prouvé.** Il dépend du jeu et du PC. « Prouver le gain », sur la fiche d'un jeu, te donne la réponse chez toi.

## Ce qu'il refuse

Couper l'antivirus, les mises à jour ou les protections du processeur. « Nettoyer » le registre. Vider la mémoire en boucle. Installer un pilote maison. Injecter quoi que ce soit dans un jeu.

Chaque valeur d'origine est notée avant d'être changée. « Remettre le PC comme avant », au bas des Optimisations, les rend toutes.

## Vie privée

Aucun compte, aucune publicité, aucune statistique. Survolt se connecte seulement quand tu lances une mesure, aux sites et aux DNS qu'il chronomètre. Tes réglages et tes mesures restent dans le dossier `Survolt-donnees`, à côté du programme.

## Limites connues

- Testé en vrai sur un seul PC : fixe, processeur AMD, carte NVIDIA. L'affichage sans carte NVIDIA a été vérifié, mais pas sur une vraie carte AMD ou Intel, ni sur un portable. [Tes retours](https://github.com/Wantre/survolt/issues) sont précieux.
- L'appli parle seulement français.
- N'utilise pas deux optimiseurs à la fois : ils se défont l'un l'autre.

## Le retirer

Clique sur « Remettre le PC comme avant », quitte Survolt depuis son icône près de l'horloge, puis supprime son dossier.

## Compiler

Il faut le [SDK .NET 10](https://dotnet.microsoft.com/download). Double-clique sur `Build.bat`, ou sur `Menu.bat` pour lancer aussi les tests.

| Dossier | Contenu |
|---|---|
| `src/Survolt.Core` | Le moteur, sans interface et sans dépendance externe |
| `src/Survolt.App` | L'interface WPF |
| `src/Survolt.Tests` | Les tests. `--logique` garde ceux qui n'ont pas besoin d'un vrai PC |
| `design` | Ce qui dessine les polices, la planète et les affiches d'exemple |
| `site` | Le site. `python site/construire.py` le génère dans `site/public` |
| `docs` | Le [plan](docs/PLAN.md) et la [direction artistique](docs/DESIGN.md) |

## Licence

[MIT](LICENSE). `Survolt.exe` contient aussi [.NET](https://github.com/dotnet/runtime) et [WPF](https://github.com/dotnet/wpf) de Microsoft, sous licence MIT. Les noms de produits cités appartiennent à leurs propriétaires ; Survolt n'est lié à aucun d'eux.
