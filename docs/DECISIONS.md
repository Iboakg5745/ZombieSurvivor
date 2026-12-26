# Décisions techniques

Toutes datées du 2026-12-25 sauf mention contraire.

| Sujet | Choix | Raison |
|---|---|---|
| Unity | 6.7 LTS (6000.7.1f1) au lieu de 6.3 LTS | Validé par l'utilisateur. C'est aussi une LTS et le projet était déjà créé avec. |
| Packages | Netcode for GameObjects 3.3.1, Transport 6.7.0, OpenXR 1.19.1, XR Interaction Toolkit 3.7.0, XR Management 6.0.0, AI Navigation 2.0.17, Animation Rigging 6.7.0, Input System 6.7.0, Test Framework 1.9.0 | Versions résolues par le Package Manager pour cet éditeur. |
| Netcode for Entities | Présent, non utilisé directement | Dépendance imposée par Netcode for GameObjects 3.x. Son démarrage automatique est remplacé par celui de Netcode for GameObjects (`UnifiedBootstrap`) : aucun serveur ne s'ouvre au lancement. |
| Démarrage VR | À la demande, `InitManagerOnStart` désactivé et `xrsdk-pre-init-library` retiré de `boot.config` | Sans ce retrait, le build contacte le runtime VR dès son lancement, ce qui a été constaté dans le journal. Contrepartie : sur un PC à deux cartes graphiques, Unity ne choisit plus d'avance celle du casque. À surveiller. |
| Rendu VR | Single Pass Instanced | Demandé par la spec. |
| Interface | UI Toolkit | Une seule description pour l'écran, et les panneaux dans le monde sont possibles pour la VR. À confirmer en phase 1 avec le pointeur VR. |
| Script backend | Mono | IL2CPP n'est pas installé avec cet éditeur. À réévaluer en phase 8 pour les performances. |
| Identité du joueur | GUID dans `identite.json` (dossier de données du jeu). `-playerId` accepte un GUID ou un texte, sans l'enregistrer | Plusieurs instances sur le même PC sans abîmer la vraie identité. |
| Nom de société | « Akrealities » | Détermine le dossier des sauvegardes ; à ne plus changer. |
| Vérifications | Par l'éditeur ouvert (CLI Unity) ; batchmode quand il est fermé | Même compilateur et mêmes tests, sans devoir fermer l'éditeur. |
| Assemblies | Créés avec leur premier script | Un assembly vide provoque un avertissement et donne une fausse impression d'avancement. |
| Assets sous licence | Dépôt GitHub à garder privé | La licence de l'Asset Store interdit de redistribuer les fichiers. |

## Phases 1 et 2 (25 et 26/12/2026)

| Sujet | Choix | Raison |
|---|---|---|
| Phases | 1 et 2 enchaînées, un seul arrêt pour les tests | Demandé par l'utilisateur, pour arriver vite à une partie jouable. |
| Réseau | Netcode for GameObjects sert au transport, à la connexion et à l'acceptation. Le jeu passe par des messages compacts maison | 64 ennemis tiennent dans un paquet : 13 octets, puis 10 par ennemi, 15 fois par seconde. Contrepartie : ni RPC ni `NetworkVariable`. |
| Adresses | IPv4 seulement, écoute sur `0.0.0.0`, port 7777 UDP réglable | Avec Unity Transport sous Windows, une écoute IPv6 refuse les invités IPv4 (vérifié). |
| Solo | Même serveur et même client qu'à plusieurs, reliés en mémoire | Un seul code à tester. Aucun port ouvert avant « Ouvrir aux amis ». |
| Partie | Un objet `ServeurPartie` et un objet racine « Partie », jetés ensemble | Une relance ne peut rien garder de l'ancienne partie. |
| Scène | Une seule, `Menu.unity`. La map est construite depuis son fichier JSON | Même chemin de chargement pour Çanakkale et pour les maps de la V2. |
| Tirs | Le tireur calcule ce qu'il touche. L'hôte vérifie cadence, munitions, origine, ligne de vue et place de l'ennemi au moment du tir | Effet immédiat même avec 100 ms de retard, sans croire le client sur parole. |
| Ennemis | `NavMeshAgent` chez l'hôte seulement, aucune collision physique, volumes de touche calculés | Coût fixe et prévisible à 64 ennemis. |
| Achats | Traités un par un par l'hôte, avec un numéro de demande | Deux joueurs ne paient pas la même porte ; une demande rejouée n'achète pas deux fois. |
| Salon | « Créer une partie » attend que l'hôte lance le premier round | Les amis ont le temps d'arriver. |
| Mort et arrivée en cours | Spectateur libre jusqu'au round suivant | Voir la partie sans la gêner. |
| Casque débranché chez l'hôte | Retour à l'écran plat, la partie continue | Un câble ne doit pas couper la partie des amis. |
| Corps | Placement des bras par un calcul maison à deux os | Même code pour soi, les autres et la VR, sans graphe d'animation par joueur. |
| Fichiers du jeu | Images, modèles, sons et polices de `Assets/_Projet`, et icône du modèle Unity, hors Git LFS | Quota LFS du compte GitHub dépassé. Commits locaux réécrits le 26/12/2026, avec accord, pour retirer les 3 fichiers LFS. LFS reste pour les gros packs. |
| Essais automatiques | Un robot remplace seulement le clavier (`-robot`) | Il passe par le même chemin qu'un vrai joueur et peut jouer à plusieurs sur un PC. |
| Coups à travers le décor | Un zombie ne frappe que si rien ne bloque à 1,2 m ou à 1,7 m de haut. Le couteau, vérifié par l'hôte, demande de voir une partie du corps | Rien ne passe un mur ni une porte fermée, mais un muret ou une caisse n'est pas un abri sûr. |
| Apparitions | Point caché de tous. Après 6 s sans en trouver, un point dans le dos des joueurs, à 9 m au moins, jamais dans leur champ de vision | Seul, il reste toujours au moins 3 points cachés. À 8 joueurs dispersés, porte fermée, il n'y en avait aucun dans 10 % des positions tirées au hasard, et le round attendait. Il en reste 6 %, le temps que quelqu'un bouge. |
| Double appui sur « utiliser » | Une seule demande à la fois, et 0,5 s entre deux | Un rebond achetait l'arme, puis des munitions pour elle. |
| Zombies en même temps | L'hôte peut baisser le plafond de 64 à 16 (Options, Multijoueur), même en pleine partie. Le nombre à tuer ne change pas | Demandé par la spec, pour les PC modestes. |
| Heure de l'hôte chez les invités | Réestimée après 8 messages de suite très en retard | Après un blocage du PC de l'hôte, les tirs des invités étaient refusés pendant environ 3 s. |
| Éclair d'un tir | Suit la sortie du canon pendant ses quelques images | En tournant vite, il restait derrière l'arme. |
| Visée au fusil sur écran plat | L'œil est 20 cm derrière la mire, au lieu de 8 | La main couvrait presque la moitié de l'image. |
| Changement de mode | L'arme en main est gardée en passant de la VR à l'écran plat, et retour | On reprenait toujours la première arme. |
| Mesures à plusieurs sur un seul PC | Un seul programme affiche le jeu, les autres tournent sans carte graphique | À 8 programmes affichés, l'hôte se fige 0,2 à 0,8 s quand les autres chargent la map. L'à-coup disparaît quand ils tournent sans affichage : il vient du partage du PC, pas du jeu. |
| Option VR « Secousses » | Agit sur le recul de l'arme dans les mains et sur les marques de blessure. 100 % au départ | Elle était affichée mais ne faisait rien. La vue ne bouge jamais sans la tête. |

## Phases 3 et 4 (26/12/2026)

| Sujet | Choix | Raison |
|---|---|---|
| Enchaînement | Phases 3 et 4 faites à la suite, sans attendre les tests des phases 1 et 2 | Demandé par l'utilisateur. La phase 3 a sa propre version poussée. |
| Arme au sol | Une arme est dans la fiche d'un joueur ou au sol, jamais aux deux. L'hôte la fait passer de l'un à l'autre dans une seule demande | C'est ce qui empêche toute perte ou copie, même si le jeu plante juste après. |
| Point de chute | Calculé par l'hôte à partir de la main et du geste, puis ramené sur un sol où l'on peut marcher | Une arme ne doit jamais tomber dans un endroit inaccessible. |
| Même arme en double | Impossible : ramasser une arme déjà possédée échange les deux | En VR, chaque arme a un seul modèle sur le joueur. |
| Jeter en VR | Lâcher l'arme dans un geste de plus de 2 m/s vers l'extérieur. Sinon, elle retourne à son étui | Aucun bouton de plus, et peu de risque de jeter une arme sans le vouloir. |
| Ramasser en VR | Main baissée à moins de 95 cm au-dessus de l'arme | Utilisable assis et sans se pencher jusqu'au sol. |
| État de la map | Une seule forme pour tous les objets : état, valeur, détail, joueur, échéance. Un message par objet qui change | Un nouveau type de machine n'ajoute aucun message réseau, et un joueur qui arrive reçoit tout d'un coup. |
| Prix et refus | La même classe `Offres` dit ce qui est permis, chez l'hôte et à l'écran | Le texte affiché ne peut pas contredire la décision de l'hôte. |
| Gestes longs | Clouer, fabriquer, rétablir le courant, donner : le joueur mesure la durée, l'hôte vérifie seulement la cadence | Un léger retard réseau n'annule plus un geste réussi. |
| Arme reçue en double | Elle garde le meilleur niveau et la plus grande réserve des deux. Le marchand refuse de vendre une arme moins bonne | Payer ou ramasser ne doit jamais faire perdre une amélioration. |
| Projectiles | Chacun calcule le même vol, par pas de 1/50 s. L'hôte seul décide de l'explosion | Un message au départ et un à la fin, au lieu d'un par image. |
| Caisse surprise | Jamais une arme déjà possédée aussi bonne. Elle change de place après 3 tirages sûrs, 1 fois sur 4, et rembourse | Payer pour rien est frustrant. |
| Atouts | Huit, quatre au plus. Perdus à la mort, pas les points | Oblige à choisir, et suit la section 5 de la spec. |
| Pièges et salve | Les morts comptent dans le round mais ne rapportent rien | Sinon, attendre derrière un piège serait la meilleure façon de gagner des points. |
| Tyrolienne | Sur écran plat, on glisse le long du fil en regardant et en tirant où l'on veut. En VR, l'image s'éteint puis le joueur est arrivé | La spec interdit tout mouvement forcé de la vue en VR. Un fondu au noir ne donne pas la nausée. |
| Explosifs | Aucun dégât aux amis. Dégâts à soi-même réglables (`degatsSurSoi`), nuls avec le gilet | Section 5 de la spec. |
| Règles de map | « Quand, Si, Alors » dans le fichier de map, 32 événements traités par image au plus | Deux règles qui se relancent sans fin ne figent pas le jeu. |
| Barrières | Une couche « Barriere » arrête les joueurs, pas les balles ni les zombies | On tire par une fenêtre, on n'en sort pas. |

## Refonte de l'image et du son (26/12/2026)
- **Lumière indirecte maison**, calculée au chargement par des rayons (Burst) dans un volume, au lieu de lightmaps : une map reste un
  simple fichier JSON, et l'éditeur de maps en profitera. L'illumination globale temps réel d'Unity 6.7 est expérimentale et trop lourde.
- **Une seule matière pour tout le décor**, avec 32 surfaces dans un tableau de textures : le décor se fusionne et coûte peu.
- **Caméra-corps jamais en VR** : la vue n'y bouge pas sans la tête. Le brouillard volumétrique d'URP ne gère pas la VR : brouillard simple.
- **Vrais enregistrements** pour les sons importants. Un cri de corbeau très ralenti fait la voix des zombies.
