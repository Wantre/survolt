# Survolt, direction artistique « Orbite »

## L'idée

Ton PC est un astre, Survolt est la station qui l'observe. Toute l'appli est **une seule scène continue** : changer de menu déplace la caméra autour de la même planète. Rien n'apparaît ni ne disparaît sans raison.

## Règles

1. **Aucune carte.** L'espace, un filet et l'alignement séparent les choses.
2. **Un accent par lieu.** Azur pour observer, cramoisi pour jouer, soufre pour régler, ambre pour surveiller, glace pour prouver.
3. **Le blanc est l'action.** Le bouton principal est toujours une dalle blanche. L'accent ne sert qu'aux repères.
4. **Chaque trait porte une donnée.** Anneaux = capteurs. Graduations = réglages. Triangles = alertes. Coordonnées du bas = températures et fréquences réelles.
5. **Une chose à la fois.** À gauche l'arc des sections, à droite une seule section.
6. **Contraste d'échelle.** Un mot énorme, le reste petit et calme.

## Couleurs

| Nom | Valeur | Rôle |
|---|---|---|
| Vide | `#04060A` | fond |
| Glace | `#E8F0F7` | texte fort, dalles |
| Brume | `#ABB5C2` | texte courant |
| Sourd | `#828D9C` | légendes |
| Azur | `#4ABDEA` | observer |
| Cramoisi | `#FF4D55` | jouer |
| Soufre | `#F6E500` | régler |
| Ambre | `#F5964A` | surveiller |

## Lettres

- **Survolt Bloc**, dessinée pour l'appli : blocs lourds, fentes horizontales, coins tranchés à 45°. Titres et grands chiffres.
- **Survolt Trait**, sa version filaire : légendes, capteurs, navigation.
- **Segoe UI Variable** : phrases et explications, en maigre quand elles flottent.

## Mouvement

- **Lancement** (3 s, un clic le passe) : une étoile s'allume, le filet s'ouvre, les anneaux se tracent, le nom s'assemble par tranches, le soleil passe derrière la planète, la caméra rejoint l'accueil. Le moteur se charge pendant ce temps : ce n'est pas une attente ajoutée.
- **Entre les menus** (0,9 s, jamais bloquant) : la planète tourne dans le sens du déplacement, la lumière et la couleur glissent, les sections entrent en roulant sur l'arc.
- **Pilote coupé** : éclipse. **Survolter** : décharge le long des anneaux.
- La scène s'arrête dès que la fenêtre n'est plus devant : elle ne coûte rien pendant un jeu.
- Si Windows est réglé sans animations, tout devient instantané.

## Les écrans ajoutés en version 2

- **Renaissance** : l'usure est la nuit. La planète entière est à droite, presque éclipsée quand le PC est à bout, en plein jour quand il est neuf. Chaque étape terminée avance le soleil.
- **Systèmes** : chaque nom est écrit en Survolt Bloc, l'effet d'abord, le moyen ensuite, un chiffre vivant et un levier. La vitrine de Mirage est calculée en direct, jamais filmée.
- **Diagnostic** (version 3) : l'arc de la planète porte la note, un trait par point gagné. Chaque domaine tient sur une ligne : son nom en Survolt Bloc, ce qu'il faut savoir, sa note.
- **Installer** (version 3) : la même planète, encore dans la nuit. Cinq leviers, un bouton, rien d'autre.

## Fabrication

`design\police.py` dessine les deux polices, `design\planete.py` calcule la carte de la planète et le grain, `design\scene.hlsl` éclaire la planète et `design\bichromie.hlsl` passe les images de jeux en deux tons (compilés avec `fxc`, profils `ps_3_0` et `ps_2_0`). `design\mirage.hlsl` contient le calcul de Mirage (compilé par `design\mirage.bat`, profil 5.0). `design\affiches.py` peint les jeux inventés que l'on voit sur le site. Tout est calculé ou dessiné : aucune image ne vient d'ailleurs.

## Le site

Il reprend la même scène : le shader de l'appli, porté en WebGL dans `site/public/scene.js`. Faire défiler la page joue le rôle des menus et déplace la caméra. La comparaison de Mirage est une vraie sortie du calcul, enregistrée : à gauche les images du jeu, à droite celles de Mirage. Les anneaux du haut affichent le PC du visiteur, lu par son navigateur et envoyé nulle part.
