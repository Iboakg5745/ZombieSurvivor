# Avancement

Mis à jour le 2026-12-26. **Phases 1 à 3 jouables, phase 4 en cours. Tests de l'utilisateur à faire.**

## Fait
- **Parties** : jouer seul, créer une partie, ouvrir aux amis une partie solo, rejoindre par IP ou nom de domaine,
  salon, relance, départ de l'hôte, retour au menu avec la raison.
- **Règles** : rounds, points, achats, porte, vie qui remonte, joueur à terre, réanimation, mort et retour au round suivant,
  reconnexion, fin de partie, réanimation limitée en solo, plafond de zombies réglable par l'hôte.
- **Armes au sol** : jeter une arme, la ramasser ou l'échanger avec ses munitions. Elle disparaît après 30 s, comptées par
  l'hôte, et clignote les 5 dernières. Jamais dupliquée : deux joueurs en même temps, départ, plantage, nouvelle partie.
- **Écran plat** : marcher, courir, sauter, s'accroupir, viser, tirer, recharger, couteau, utiliser ; clavier, souris, manette,
  touches modifiables.
- **VR** : joystick, rotation par crans ou continue, étuis, visée, rechargement à la main, couteau par vrai geste, achats, porte,
  réanimation, vibrations, gaucher, jeu assis.
- **Contenu** : map de test « Le camp de la plage », un zombie, FN Browning M1903, Mauser M1903, couteau, effets, 57 sons.
- **Menus et affichage en jeu** : création, connexion, options, pause, scores, fin de partie, noms des amis. En VR : menus sur un
  panneau fixe avec un pointeur par main et un clavier affiché, montre sur le dos de la main, aide et annonces dans le monde.

## Relecture des phases 1 et 2 (26/12)
Tout le code du jeu a été relu face à la spec, sections 4, 5, 6, 8 et 10. Corrigé, chacun avec son test automatique, sauf le dernier, contrôlé sur des photos du jeu :
- un joueur revenu très vite restait figé à son ancienne place chez les autres ;
- « Lancer » depuis le salon n'attendait pas un joueur encore en chargement ;
- un round pouvait commencer sans personne sur la map, et bloquer l'hôte en spectateur ;
- les zombies frappaient à travers les murs et la porte fermée, et l'hôte acceptait un coup de couteau à travers un mur ;
- les tirs des invités étaient refusés environ 3 s après un blocage du PC de l'hôte ;
- un double appui sur « utiliser » achetait l'arme, puis des munitions ;
- recharger pendant la manœuvre du verrou ne faisait rien ;
- en VR, tomber en réanimant un ami empêchait de réanimer jusqu'à la mort suivante ;
- l'option VR « Secousses » ne faisait rien ;
- le plafond de zombies de l'hôte, prévu par la spec, n'existait pas ;
- un groupe dispersé pouvait attendre longtemps le zombie suivant, faute de point d'apparition caché ;
- l'éclair du canon se décalait quand on tournait vite, et passer de la VR à l'écran plat faisait changer d'arme ;
- en visant au Mauser sur écran plat, la main couvrait presque la moitié de l'image.

L'à-coup de 0,2 à 0,8 s de l'essai de charge est expliqué : il n'arrive que si 8 jeux affichés chargent la map en même temps
sur le même PC. Avec un seul jeu affiché, il disparaît.

## Vérifié automatiquement
- Compilation sans erreur. 214 tests EditMode et 92 tests PlayMode réussis, dans l'éditeur.
- Armes au sol : 4 robots en réseau avec 100 ms de retard et 5 % de paquets perdus en ont jeté 6 et ramassé 6, avec le même
  compte chez tous et aucune erreur.
- Une vraie partie jouée par un robot : combat, achat, relance, retour au menu, abandon pendant le chargement.
- Une vraie partie VR avec casque et manettes simulés : prendre le pistolet, tuer, passer sur écran plat et revenir.
- Points d'apparition de la map : où que soit un joueur seul, au moins 3 sont cachés (9 porte ouverte). Aucun endroit
  accessible où les zombies ne peuvent pas toucher un joueur.
- Build Windows (232 Mo) joué par des robots, plusieurs programmes sur le même PC, sans aucune erreur : 4 joueurs avec 100 ms
  de retard, 5 % de paquets perdus et une relance ; départ de l'hôte, les invités reviennent au menu avec « L'hôte a quitté
  la partie. » ; un joueur qui ne se défend pas est bien mis à terre.
- Charge : 64 zombies et 8 joueurs, sans la limite de l'écran, un seul jeu affiché à la fois et les autres sans carte
  graphique. PC : Core Ultra 9 285K, RTX 5080, 128 Go. Une installation tournait encore en fond, légèrement.

  | Jeu mesuré | Images par seconde | 99 % des images en moins de | Pire image |
  |---|---|---|---|
  | Hôte, 1920 × 1080 | 426 | 3,2 ms | 12 ms |
  | Hôte, 3440 × 1440 | 382 | 3,7 ms | 12 ms |
  | Invité, 1920 × 1080 | 504 | 2,9 ms | 28 ms, à l'arrivée |

## Pas vérifié
- **La VR avec un vrai casque** : confort, visée, tailles, rechargement, vibrations, lisibilité, performances. Les réglages
  sont des estimations.
- Une partie entre deux réseaux différents, avec la redirection de port d'une box.
- Le clavier, la souris et la manette réels : les tests simulent les commandes.
- Les sons à l'oreille, et l'équilibre des armes et des rounds.
- Le build sur un autre PC, et les performances sur un PC plus modeste.

## Limites connues
- Les doigts ont des poses fixes et peuvent traverser légèrement une poignée.
- Une seule map et un seul type de zombie : la suite arrive aux phases suivantes.
- À 8 joueurs très dispersés, porte fermée, le zombie suivant peut attendre que quelqu'un bouge ou se tourne.
- Messages sans gravité dans le journal : `Curl error 23` (statistiques du moteur) et `XR_ERROR_FORM_FACTOR_UNAVAILABLE` (pas de casque).
- Le modèle Unity a laissé `SampleScene.unity`, `TutorialInfo` et `Readme.asset`. Suppression possible avec l'accord de l'utilisateur.

## Bloqué
- Le quota Git LFS du compte GitHub est dépassé. Plus aucun fichier du projet n'utilise LFS, mais un pack ajouté hors de
  `Assets/_Projet` l'utiliserait et bloquerait de nouveau l'envoi.

## Prochaine action
Attendre le retour de l'utilisateur sur `docs/TESTS_MANUELS.md`, puis commencer la phase 3.
