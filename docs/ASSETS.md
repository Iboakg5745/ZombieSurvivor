# Assets

## Utilisés dans le jeu
| Quoi | Source | Licence | Où | Poids |
|---|---|---|---|---|
| Corps, pantalon, chaussures, tee-shirt | « npc casual set 00 », Asset Store, acheté par l'utilisateur | Licence de l'Asset Store ; texte non relu | `Assets/_Projet/Tiers/NpcCasualSet00` | 4 Mo |
| 17 animations humaines environ | « City Characters », Asset Store, acheté par l'utilisateur | Licence de l'Asset Store ; texte non relu | `Assets/_Projet/Tiers/CityCharacters` | 10 Mo |
| Uniformes, coiffes, textures des personnages | Fabriqués par `Outils/Personnages` (Blender, Python) à partir du premier pack | Dérivés du pack : mêmes limites | `Assets/_Projet/Modeles/Personnages` | 14 Mo |
| Browning M1903, Mauser M1903, couteau, munitions | Fabriqués par `Outils/Armes` (Blender, Python) | Création du projet | `Assets/_Projet/Modeles/Armes` | 10 Mo |
| Éclairs, fumée, sang, impacts | Calculés par `Outils/Effets` | Création du projet | `Assets/_Projet/Materiaux/Effet*` | 1 Mo |
| Sons calculés | Synthétisés par `Outils/Sons/fabriquer.py` | Création du projet | `Assets/_Projet/Sons` | 60 Mo avec les suivants |
| Tirs, explosions, zombies, pas, ambiance, musique, rounds | Fabriqués par `Outils/Sons/prises.py` à partir d'enregistrements de UniStorm (foudre, tonnerre, vent, pluie, grêle, feu, pas), Living Birds (corbeaux) et Flare Gun (culasse, combustion), Asset Store | Dérivés des packs | `Assets/_Projet/Sons` | |
| 32 surfaces du décor | Fabriquées par `Outils/Matieres/surfaces.py` à partir de textures de UniStorm, Altos, Airport Pack, Modular Pumping Station et Industrial Fabric Pack, Asset Store ; le reste est calculé | Dérivés des packs | `Assets/_Projet/Modeles/Maps/Textures/Surfaces_*.png` | 132 Mo |
| 51 pièces de décor et machines, textures, ciel | Fabriqués par `Editor/Maps` et `Outils/textures_maps.py` | Création du projet | `Assets/_Projet/Modeles/Maps` | 16 Mo |
| Police Inter | rsms.me/inter | SIL Open Font License 1.1 | `Assets/_Projet/Tiers/Inter` | 1 Mo |

Le dépôt GitHub doit rester **privé** : il contient des fichiers de l'Asset Store.

## Déjà téléchargés sur ce PC et utiles
Contenu lu dans les fichiers `.unitypackage` du cache. Rendu, échelle et animations restent à vérifier à l'import.

| Asset | Contenu vu | Usage envisagé | Phase |
|---|---|---|---|
| Weapons FREE - Low Poly (ithappy) | 12 prefabs : pistolet, revolver ou barillet, fusil, fusil de précision, fusil à pompe, couteau, hache, battes, chargeur séparé | Premières armes, mêlée, test du rechargement VR grâce au chargeur séparé | 2 |
| Flare Gun (Rokay3D) | pistolet, cartouche, projectile, 5 sons | Pistolet lance-fusées, fusées éclairantes | 5, 7 |
| Survival Props Pack 10 (Anni) | 40 prefabs : bandage, stimulant, attelle, pelle, hache, jerrican, clés, câble, piles, jumelles | Soins, pièces de fabrication, objets de quête | 4, 7 |
| Industrial Workbench Pack (EVOLVE) | 111 prefabs, versions URP : établi, étau, outils, étagères | Établi de fabrication | 4 |
| Modular Pumping Station (Abandoned World) | 267 prefabs : murs, sols, tuyaux, tableaux électriques, tonneaux, caisses, escaliers | Tunnels, dépôt, électricité ; style trop moderne à filtrer | 7 |
| Industrial Fabric Pack (EVOLVE) | 36 prefabs, versions URP : bâches et tissus | Tranchées, hôpital de campagne | 7 |
| Living Birds (Dinopunch) | corbeau et petits oiseaux, 16 sons | Oiseaux zombifiés, ambiance | 6 |
| Altos (OccaSoftware) | nuages, pluie, éclairs pour URP | Météo. Compatibilité avec Unity 6.7 et la VR à vérifier | 7, 8 |
| UniStorm (Black Horizon) | météo, brume, sons, préfab VR | Autre solution météo. N'en garder qu'une | 7, 8 |
| AllSky Free (rpgwhitelock) | 10 ciels | Ciel de nuit simple, solution légère | 7 |

Non retenus : aéroports, chambre, meubles, Spring Isles, Travel Set, Google Maps, AR. Les outils KAMGAM peuvent servir à découper des modèles pour le démembrement.

L'inventaire vient du cache local. Les assets achetés mais jamais téléchargés n'y figurent pas.

## À trouver
Format FBX, échelle en mètres, matériaux URP, licence autorisant l'usage dans un jeu. Le prefab à remplacer sera ajouté à la création de chaque élément.

| Type | Quantité | Squelette et animations | Priorité | Prefab à remplacer |
|---|---|---|---|---|
| Zombies soldats 1915, armées variées | 4 à 6 | Humanoid ; attente, marche, course, attaque, chute, ramper, mort ; membres séparables | Haute (phase 2) | créé en phase 2 |
| Corps de joueur 1915 et mains VR | 2 à 4 corps, 1 paire de mains | Humanoid avec doigts ; locomotion | Haute (phase 1) | créé en phase 1 |
| Armes de 1915 : fusils à verrou, revolvers, mitrailleuse | 10 à 15 | Culasse, chargeur et détente en pièces séparées | Haute (phase 5) | créé en phase 5 |
| Armes modernes | 15 à 20 | Pièces mobiles séparées | Moyenne (phase 5) | créé en phase 5 |
| Chien, ours, tigre, sanglier, rat ou loup | 1 de chaque | Marche, course, attaque, mort | Moyenne (phase 6) | créé en phase 6 |
| Tranchées, sacs de sable, barbelés, ruines, fort, canons côtiers | 1 ensemble modulaire | Pièces sur grille | Haute (phase 7) | catalogue de pièces, phase 2 |
| Navires, épaves, mines navales | 3 à 5 | Aucun | Moyenne (phase 7) | créé en phase 7 |
| Sons : tirs, impacts, zombies, pluie, artillerie, musique | environ 150 | WAV, mono pour les sons dans l'espace | Haute (phase 8) | créé en phase 8 |

## Licences à vérifier
Pour chaque import : garder le nom, l'éditeur, le lien et le type de licence dans ce fichier. Les packs « FREE »
de l'Asset Store suivent en principe la même licence que les payants ; à confirmer sur leur page.
