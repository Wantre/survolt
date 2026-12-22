# Survolt, plan complet

Logiciel Windows portable (un seul `.exe`) qui tire le maximum du PC, en automatique ou à la main, et qui **prouve** ce qu'il apporte avec des mesures.

## 1. La demande, reformulée

| Demandé | Ce que Survolt fait |
|---|---|
| Zone gaming, bien plus de FPS | Bibliothèque de jeux, boost automatique au lancement, vrai compteur de FPS, diagnostic du goulot (processeur ou carte graphique), réglages NVIDIA par jeu, guide « objectif 100 FPS » |
| PC qui ne bug plus | Page Santé : plantages, erreurs disque, pilotes, espace, conflits, avec la solution à côté |
| Navigateurs fluides | Détection, caches, réglages, programmes de fond freinés s'ils gênent, DNS le plus rapide |
| Recherche et fichiers rapides | Index maison qui lit directement la table NTFS du disque |
| Setup auto et setup manuel | Bouton unique « Survolter », ou chaque réglage à la main |
| Auto qui tourne tout le temps | Pilote automatique qui s'adapte à ce que tu fais, toutes les secondes |
| Voir un vrai gain | Mesures avant/après, test sous charge, test A/B en plein jeu |
| Tourner en fond | Icône près de l'horloge, mini-affichage en jeu |

### Ce qui est vrai et ce qui ne l'est pas
- **« 100 fois plus rapide partout » n'existe pas.** Aucun logiciel ne multiplie la vitesse d'un processeur. Survolt n'affiche donc que des chiffres mesurés, y compris quand le gain est nul.
- **La recherche de fichiers, elle, peut vraiment être plus de 100 fois plus rapide** : l'index répond en millisecondes là où l'explorateur parcourt le disque.
- **50 → 100+ FPS** : les réglages Windows n'y arrivent pas seuls. Ils réduisent surtout les saccades. Le doublement vient de la carte (DLSS, génération d'images, Smooth Motion sur RTX 50). Survolt dit quoi activer selon le jeu et ce qui limite.

### Ce que Survolt refuse de faire
Désactiver l'antivirus, les mises à jour ou les protections du processeur, « nettoyer le registre », vider la RAM en boucle, installer un pilote maison. Soit c'est dangereux, soit ça ralentit.

## 2. Le PC visé
N'importe quel PC sous Windows 10 ou 11, en 64 bits. Rien n'est écrit pour une machine précise : Survolt lit le processeur (nombre de cœurs, blocs de cache), la carte graphique, la mémoire, les disques et l'écran, puis choisit ses réglages et ses conseils d'après ce qu'il trouve.

## 3. Techniques

**Maison**
1. **Voie rapide** : sur un Ryzen à deux blocs de cache, les applis de fond sont dirigées vers le second bloc. Le jeu garde le premier et son cache pour lui seul. On n'a pas besoin de toucher au jeu, donc aucun souci avec les anti-triche.
2. **Stabilisateur** : quand le processeur sature, l'appli de fond qui abuse passe temporairement derrière celle que tu utilises, puis est rendue à son état d'origine.
3. **Preuve A/B en jeu** : boost coupé puis actif, en alternance, avec les FPS réels. Verdict « gain fiable » ou « pas de différence », et l'Auto retient le résultat pour ce jeu.
4. **Index éclair** : lecture directe de la table NTFS.
5. **Retour garanti** : chaque valeur d'origine est notée avant modification. Même après un plantage, tout peut être rendu.

**Existantes** : EcoQoS, priorités, CPU Sets, plans d'alimentation, réglages NVIDIA (NVAPI), traces ETW pour les FPS, NVML pour la carte.

## 4. Architecture
```
Survolt/
  Menu.bat  Build.bat  README.md
  docs/               plan et direction artistique
  site/               site web, en français et en anglais
  design/             police, planète et lumière, régénérables
  src/Survolt.Core    moteur, sans interface
  src/Survolt.App     interface WPF
  src/Survolt.Tests   tests automatiques
```
C# / .NET 10, WPF, zéro dépendance externe. Données dans `Survolt-donnees` à côté de l'exe.

## 5. Interface
Identité « Orbite », décrite dans [DESIGN.md](DESIGN.md) : une planète en temps réel, une seule scène continue dont la caméra tourne quand on change d'écran, deux polices dessinées pour l'appli.

| Onglet | Contenu |
|---|---|
| Accueil | État, bouton Survolter, mesures en direct, dernier jeu, points à régler, journal de l'Auto |
| Jeux | Bibliothèque, fiche par jeu, réglages, FPS, preuve A/B, objectif 100 FPS |
| Optimisations | Tous les réglages expliqués, effet et risque affichés, un interrupteur chacun |
| Applications | Ce qui tourne, ce qui se lance au démarrage |
| Internet | Navigateurs, DNS, vitesse des pages |
| Fichiers | Recherche, nettoyage, gros fichiers |
| Santé | Problèmes trouvés et réparations |
| Gains | Avant/après, test sous charge, historique |
| Réglages | Démarrage, mini-affichage, raccourcis, tout annuler |

## 6. Les lots
| Lot | Contenu | Fini quand |
|---|---|---|
| 1. Socle | Appels Windows, table des processus, capteurs, journal d'annulation | Les tests comparent les valeurs à celles de Windows |
| 2. Réglages | Catalogue, détection, application, annulation | Appliquer puis annuler rend l'état exact d'avant |
| 3. Pilote auto | Détection d'activité, décisions, application, restauration après plantage | Décisions testées cas par cas |
| 4. Jeux | Bibliothèques Steam/Epic/GOG/Xbox/Roblox/Minecraft, FPS, NVIDIA, A/B | FPS mesurés sur une vraie appli |
| 5. Internet | Navigateurs, DNS, pages | Mesures réelles affichées |
| 6. Fichiers | Index, nettoyage sûr, gros fichiers | Ne suit jamais un lien, ne sort jamais des dossiers prévus |
| 7. Applications et santé | Processus, démarrage, diagnostics | Des problèmes déjà connus sont bien retrouvés |
| 8. Gains | Mesures, test sous charge, historique | Chiffres reproductibles |
| 9. Interface | Les 9 écrans, zone de notification, mini-affichage | Chaque écran vérifié en image |
| 10. Livraison | Exe portable, lanceurs, notice | L'exe se lance seul, tests au vert |
| 11. Publication | Code public, site, version à télécharger | Le site répond, l'empreinte du fichier publié correspond |
