# Avancement

Mis à jour le 2026-12-26. **Phases 1 à 4 jouables. Refonte de l'image et du son en cours (ambiance « caméra-corps »).
Tests de l'utilisateur à faire.**

## Fait
- **Parties** : jouer seul, créer une partie, ouvrir aux amis une partie solo, rejoindre par IP ou nom de domaine,
  salon, relance, départ de l'hôte, retour au menu avec la raison.
- **Règles** : rounds, points, achats, porte, vie qui remonte, joueur à terre, réanimation, mort et retour au round suivant,
  reconnexion, fin de partie, réanimation limitée en solo, plafond de zombies réglable par l'hôte.
- **Armes au sol** : jeter une arme, la ramasser ou l'échanger avec ses munitions. Elle disparaît après 30 s, comptées par
  l'hôte, et clignote les 5 dernières. Jamais dupliquée : deux joueurs en même temps, départ, plantage, nouvelle partie.
- **Économie** : tableau électrique, 8 atouts (4 au plus), caisse surprise qui déménage, forge à 3 niveaux, armes et munitions
  aux murs, grenades, barricades à clouer, piège électrique, mortier, tyrolienne, 2 établis (leurre, mine), marchand, porte à
  débris, don de points entre joueurs, repères visibles par tous.
- **Événements** : 6 bonus laissés par les zombies, 5 défis, brouillard, obus, et des règles « Quand, Si, Alors » écrites dans
  le fichier de map et contrôlées par le validateur.
- **Écran plat** : marcher, courir, sauter, s'accroupir, viser, tirer, recharger, couteau, utiliser, lancer une grenade, poser un
  équipement, marquer ; clavier, souris, manette, touches modifiables.
- **VR** : joystick, rotation par crans ou continue, étuis, visée, rechargement à la main, couteau par vrai geste, achats, porte,
  réanimation, grenade lancée d'un vrai geste, machines et clous à la main, repères, vibrations, gaucher, jeu assis.
- **Contenu** : map de test « Le camp de la plage », un zombie, FN Browning M1903, Mauser M1903, couteau, effets, 98 sons.
- **Menus et affichage en jeu** : création, connexion, options, pause, scores, fin de partie, noms des amis. En VR : menus sur un
  panneau fixe avec un pointeur par main et un clavier affiché, montre sur le dos de la main, aide et annonces dans le monde.

## Refonte de l'image et du son (26/12, en cours)
Fait :
- **Matières** : 32 surfaces réalistes (relief, rugosité, creux) sur tout le décor ; arêtes usées, boue au pied des murs, pluie qui
  mouille, relief dans la terre. Zombies à la peau translucide et grise, uniformes pourris.
- **Lumière** : lumière indirecte calculée au chargement (ciel et lampes), brouillard volumétrique, ombres douces, occlusion, reflets,
  bloom, tons ACES, exposition automatique, ciel nuageux avec la lune, salves d'artillerie qui éclairent l'horizon.
- **Caméra-corps** (écran plat seulement) : objectif large, grain, souffle, pas, chocs, retard en tournant, date incrustée. Réglable
  jusqu'à zéro. L'arme et le viseur restent sur la vraie direction du tir.
- **Lampe de tranchée** pour chaque joueur, vue par les autres : touche F, croix droite, ou clic long du joystick en VR.
- **Options, onglet « Image »** : 4 niveaux, choix selon le PC, réglage sûr, tous les réglages séparés, écran et casque à part.
- **Affichage en jeu** plus petit et désaturé ; la vie n'apparaît que blessé.
- **Sons** : tirs, explosions, zombies, pas, ambiance et rounds refaits à partir de vrais enregistrements ; musique en trois couches
  qui suit le danger, canons au loin.

Reste : la grande map Çanakkale, l'eau et le terrain, les effets de combat (sang, fumée, feu), le décor du menu, les mesures et le build.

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
- Compilation sans erreur. 281 tests EditMode et 136 tests PlayMode réussis, dans l'éditeur.
- Build Windows de la refonte (361 Mo) : contrôle automatique réussi, puis un robot y joue 45 s sans erreur. La partie à plusieurs, les
  mesures par niveau de qualité et la VR n'ont pas encore été rejouées sur ce build.
- Chaque machine servie avec les vraies commandes, sur écran plat et à la main en VR (casque et manettes simulés), sans payer
  deux fois. Chacune s'atteint à pied depuis le départ. Chaque état de chaque machine affiché dans le vrai jeu. Aucune mémoire
  allouée à chaque image, tout en marche.
- Économie : 4 robots pendant 3 minutes avec 100 ms de retard et 5 % de paquets perdus. Aucune erreur, et le même compte chez
  tous : 39 explosions, 34 bonus, 11 armes jetées, 10 ramassées, courant, marchand, brouillard et obus. Ils se sont servis de
  toutes les machines, sauf la forge : elle n'est vérifiée que par les tests ci-dessus.
- Armes au sol : 4 robots en réseau avec 100 ms de retard et 5 % de paquets perdus en ont jeté 6 et ramassé 6, avec le même
  compte chez tous et aucune erreur.
- Une vraie partie jouée par un robot : combat, achat, relance, retour au menu, abandon pendant le chargement.
- Une vraie partie VR avec casque et manettes simulés : prendre le pistolet, tuer, passer sur écran plat et revenir.
- Points d'apparition de la map : où que soit un joueur seul, au moins 3 sont cachés (9 porte ouverte). Aucun endroit
  accessible où les zombies ne peuvent pas toucher un joueur.
- Build Windows (237 Mo) joué par des robots, plusieurs programmes sur le même PC, sans aucune erreur : 4 joueurs avec 100 ms
  de retard, 5 % de paquets perdus et une relance ; départ de l'hôte, les invités reviennent au menu avec « L'hôte a quitté
  la partie. » ; un joueur qui ne se défend pas est bien mis à terre.
- Charge : 64 zombies et 8 joueurs, sans la limite de l'écran, un seul jeu affiché à la fois et les autres sans carte
  graphique. PC : Core Ultra 9 285K, RTX 5080, 128 Go. L'éditeur Unity était ouvert en fond. Avant la phase 4, l'hôte tenait
  426 images par seconde en 1920 × 1080.

  | Jeu mesuré | Images par seconde | 99 % des images en moins de | Pire image |
  |---|---|---|---|
  | Hôte, 1920 × 1080 | 341 | 4,6 ms | 13 ms |
  | Hôte, 3440 × 1440 | 295 | 5,1 ms | 16 ms |
  | Invité, 1920 × 1080 | 484 | 3,0 ms | 35 ms, à l'arrivée |

## Pas vérifié
- **La VR avec un vrai casque** : confort, visée, tailles, rechargement, vibrations, lisibilité, performances. Les réglages
  sont des estimations.
- Une partie entre deux réseaux différents, avec la redirection de port d'une box.
- Le clavier, la souris et la manette réels : les tests simulent les commandes.
- Les sons à l'oreille : aucun des 98 n'a été écouté. L'équilibre des armes, des rounds et des prix : ce sont des estimations.
- Le build sur un autre PC, et les performances sur un PC plus modeste.

## Limites connues
- Les doigts ont des poses fixes et peuvent traverser légèrement une poignée.
- Une seule map, un seul type de zombie et deux armes à feu : la caisse surprise et le marchand proposent donc peu de choix. La
  suite arrive aux phases suivantes.
- L'établi sait aussi fabriquer une arme, mais la map de test n'en propose pas : il faut d'abord les armes de la phase 5.
- Une arme améliorée ne change pas d'aspect : son niveau s'affiche avec son nom.
- À 8 joueurs très dispersés, porte fermée, le zombie suivant peut attendre que quelqu'un bouge ou se tourne.
- Messages sans gravité dans le journal : `Curl error 23` (statistiques du moteur) et `XR_ERROR_FORM_FACTOR_UNAVAILABLE` (pas de casque).
- Le modèle Unity a laissé `SampleScene.unity`, `TutorialInfo` et `Readme.asset`. Suppression possible avec l'accord de l'utilisateur.

## Bloqué
- Le quota Git LFS du compte GitHub est dépassé. Plus aucun fichier du projet n'utilise LFS, mais un pack ajouté hors de
  `Assets/_Projet` l'utiliserait et bloquerait de nouveau l'envoi.

## Prochaine action
Attendre le retour de l'utilisateur sur `docs/TESTS_MANUELS.md`. La phase 5 commence par `docs/WEAPONS.md` (les 80 armes), à valider
avec lui avant toute production.
