# Avancement

Mis à jour le 2026-12-26. **Phases 1 et 2 jouables. Relecture, mesures et tests de l'utilisateur à faire.**

## Fait
- **Parties** : jouer seul, créer une partie, ouvrir aux amis une partie solo, rejoindre par IP ou nom de domaine,
  salon, relance, départ de l'hôte, retour au menu avec la raison.
- **Règles** : rounds, points, achats, porte, vie qui remonte, joueur à terre, réanimation, mort et retour au round suivant,
  reconnexion, fin de partie, réanimation limitée en solo.
- **Écran plat** : marcher, courir, sauter, s'accroupir, viser, tirer, recharger, couteau, utiliser ; clavier, souris, manette,
  touches modifiables.
- **VR** : joystick, rotation par crans ou continue, étuis, visée, rechargement à la main, couteau par vrai geste, achats, porte,
  réanimation, vibrations, gaucher, jeu assis.
- **Contenu** : map de test « Le camp de la plage », un zombie, FN Browning M1903, Mauser M1903, couteau, effets, 57 sons.
- **Menus et affichage en jeu** : création, connexion, options, pause, scores, fin de partie, noms des amis. En VR : menus sur un
  panneau fixe avec un pointeur par main et un clavier affiché, montre sur le dos de la main, aide et annonces dans le monde.

## Vérifié automatiquement
- Compilation sans erreur. 189 tests EditMode et 78 tests PlayMode réussis, dans l'éditeur.
- Une vraie partie jouée par un robot : combat, achat, relance, retour au menu, abandon pendant le chargement.
- Une vraie partie VR avec casque et manettes simulés : prendre le pistolet, tuer, passer sur écran plat et revenir.
- Build Windows (232 Mo), plusieurs programmes sur le même PC, joués par des robots, sans aucune erreur :
  3 joueurs pendant 45 s ; 4 joueurs avec 100 ms de retard, 5 % de paquets perdus et une relance.
  Les invités reviennent au menu avec « L'hôte a quitté la partie. »
- Charge : 8 joueurs et 64 zombies, les 8 programmes sur le même PC en 640 × 360. Chacun reste à la limite de l'écran, environ
  176 images par seconde (5,6 ms pour 99 % des images), sans erreur.

## Pas vérifié
- **La VR avec un vrai casque** : confort, visée, tailles, rechargement, vibrations, lisibilité. Les réglages sont des estimations.
- Une partie entre deux réseaux différents, avec la redirection de port d'une box.
- Le clavier, la souris et la manette réels : les tests simulent les commandes.
- Les sons à l'oreille, et l'équilibre des armes et des rounds.
- Les performances sans la limite de l'écran, hôte et invité séparés, puis en VR.
- Le build sur un autre PC.
- Le code des phases 1 et 2 n'a pas encore eu sa relecture complète.

## Limites connues
- Un à-coup unique de 0,2 à 0,6 s par partie dans l'essai de charge. Cause inconnue.
- L'éclair du canon ne suit pas l'arme quand on tourne très vite en tirant.
- En visant au Mauser sur écran plat, la main occupe beaucoup de place en bas de l'image.
- Les doigts ont des poses fixes et peuvent traverser légèrement une poignée.
- Un joueur qui passe de la VR à l'écran plat reprend sa première arme.
- Une seule map et un seul type de zombie : la suite arrive aux phases suivantes.
- Messages sans gravité dans le journal : `Curl error 23` (statistiques du moteur) et `XR_ERROR_FORM_FACTOR_UNAVAILABLE` (pas de casque).
- Le modèle Unity a laissé `SampleScene.unity`, `TutorialInfo` et `Readme.asset`. Suppression possible avec l'accord de l'utilisateur.

## Bloqué
- Le push sur `origin` est refusé : quota Git LFS du compte GitHub dépassé, à cause de l'icône `URP.png` du modèle Unity.
  Il faut l'accord de l'utilisateur pour réécrire les commits locaux, ou augmenter le quota.

## Prochaine action
Relire tout le code des phases 1 et 2, mesurer 64 zombies et 8 joueurs, puis attendre le retour sur `docs/TESTS_MANUELS.md`.
