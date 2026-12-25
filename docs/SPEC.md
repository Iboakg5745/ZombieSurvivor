> Demande d'origine, copiée telle quelle, avec deux changements décidés le 2026-12-25 :
> Unity 6.7 LTS remplace 6.3 LTS ; chaque version jouable est poussée sur GitHub (`origin`)
> sans redemander. Tout autre envoi en ligne reste soumis à accord.

Projet : FPS zombie coopératif VR + écran plat (Unity)

Tu es le développeur principal de ce jeu. Je suis seul sur le projet, à l'aise en développement, et je teste moi-même sur mon PC et avec mes casques. Réponds-moi en français.

Tu es lancé à la racine d'un projet Unity vide, créé avec le modèle URP (Universal 3D).

1. Le jeu en bref
Survie coopérative par rounds contre des zombies, de 1 à 8 joueurs.
Joueurs VR et joueurs sur écran plat dans la même partie.
Un joueur héberge depuis le jeu, comme quand on ouvre un monde Minecraft. Les autres rejoignent avec son IP et son port.
Ambiance : horreur, guerre, gore. Cadre : bataille de Çanakkale (Dardanelles / Gallipoli, 1915), avec une dérive surnaturelle.
Interface et textes en français uniquement.
Usage privé, entre amis.

V1 : le jeu complet, sans éditeur de maps.
V2 : l'éditeur de maps intégré au jeu. Ne le développe pas avant mon accord, mais l'architecture de la V1 doit le rendre possible (section 11).

2. Façon de travailler
Commence par inspecter le projet : version d'Unity, packages, système, chemin de l'exécutable Unity. Le projet vise Unity 6.7 LTS. Si la version est différente, dis-le-moi avant de continuer.
Crée ces fichiers et tiens-les à jour :
CLAUDE.md : règles du projet, architecture, commandes utiles. Court, car il est relu à chaque session.
docs/PLAN.md : phases, tâches et critères de validation.
docs/PROGRESS.md : ce qui est fait, ce qui reste, bugs connus, prochaine action.
docs/DECISIONS.md : choix techniques et raisons.
docs/ASSETS.md : assets à trouver ou acheter, avec le prefab à remplacer pour chacun.
docs/TESTS_MANUELS.md : ce que je dois tester moi-même, étape par étape.
Copie ce prompt dans docs/SPEC.md. En cas de doute ou de nouvelle session, relis CLAUDE.md, docs/PROGRESS.md et la partie concernée de docs/SPEC.md.
Travaille phase par phase (section 12). Dans une phase, avance sans me demander de valider chaque détail. À la fin de la phase, arrête-toi, donne-moi la liste de tests manuels et attends mon retour.
Pose une question seulement si la réponse change vraiment l'architecture ou coûte cher à corriger. Sinon, choisis, et note le choix dans DECISIONS.md.
Initialise Git avec un .gitignore Unity et Git LFS pour les gros fichiers. Fais un commit local à chaque étape qui fonctionne. Ne pousse rien en ligne sans mon accord.
Sois honnête sur l'état du travail. Ne dis jamais qu'une fonction marche si tu ne l'as pas vérifiée. Distingue « compile », « tests automatiques réussis » et « à tester par moi en VR ».
Pas de faux code, de TODO caché ni de fonction vide présentée comme terminée.
Règles propres à Unity
N'écris pas à la main le YAML des scènes et prefabs. Génère-les avec des scripts d'éditeur C# relançables sans créer de doublons, accessibles depuis un menu Tools/Projet/.... Ils ne doivent pas écraser mes modifications manuelles sans prévenir.
Vérifie la compilation avec Unity en -batchmode et lis le fichier de log. Lance les tests EditMode et PlayMode avec Unity Test Framework.
Unity en batchmode ne peut pas ouvrir un projet déjà ouvert dans l'éditeur. Si le projet est verrouillé, demande-moi de fermer Unity. Ne tue pas le processus.
N'invente pas de numéros de version ni d'API de mémoire. Installe les packages via le Package Manager, puis lis la version réellement installée et son code dans Library/PackageCache.
Conserve les fichiers .meta.
Découpe le code en Assembly Definitions pour séparer cœur, réseau, joueur, armes, ennemis, maps, UI, éditeur et tests.
3. Base technique
Unity 6.7 LTS, C#, URP. Cible : Windows 64 bits.
Netcode for GameObjects + Unity Transport en UDP. Connexion directe, sans Relay, Lobby ni compte Unity en ligne.
OpenXR + XR Interaction Toolkit pour la VR.
Input System : clavier/souris, manette et contrôleurs VR.
AI Navigation : NavMesh construit pendant l'exécution.
Animation Rigging pour l'IK du corps, sauf si une autre solution est justifiée dans DECISIONS.md.

Casques : Quest 3 et Quest 3S en PC VR (Link, Air Link, Steam Link ou Virtual Desktop). Pas de version Quest autonome.

Un seul exécutable pour tous. Le choix VR / écran plat se fait dans le menu principal. OpenXR ne démarre que si le joueur choisit la VR. Si aucun casque n'est détecté, affiche un message clair et reste sur écran plat.

4. Réseau et hébergement
Héberger et rejoindre
L'hôte joue et héberge dans le même programme, en VR ou sur écran plat.
Deux chemins : « Créer une partie multijoueur » dans le menu, ou « Ouvrir aux amis » depuis une partie solo en cours.
Pour permettre l'ouverture en cours de partie sans redémarrer, une partie solo peut déjà être un hôte qui refuse les connexions tant qu'elle n'est pas ouverte.
Le serveur écoute sur toutes les interfaces. Port réglable, 7777 UDP par défaut. Affiche l'IP locale, le port et la mention « UDP ».
« Rejoindre » : pseudo, IP ou nom de domaine, port. Mémorise les dernières adresses.
Aucun mot de passe, liste blanche, kick ou ban. Aucun chat vocal ou texte.
8 joueurs maximum, hôte compris.
À la connexion, vérifie la version du jeu, la map et son empreinte (hash). Affiche des erreurs compréhensibles : partie pleine, version différente, map absente, serveur injoignable, partie fermée.
Si l'hôte quitte, les clients reviennent au menu avec un message. Pas de migration d'hôte.
Autorité
Le serveur décide de tout ce qui compte : ennemis, vie, dégâts, points, inventaires, munitions, achats, caisse, portes, rounds, quêtes, objets au sol.
Chaque joueur contrôle son propre déplacement, sa tête et ses mains, pour que la VR reste fluide.
Tir : effet immédiat chez le tireur, qui signale l'impact. Le serveur vérifie arme, munitions, cadence, portée et cohérence, puis applique les dégâts. Tiens compte de la latence : un ami à 100 ms doit pouvoir toucher ce qu'il voit.
Un achat, un ramassage ou un échange ne peut jamais être validé deux fois, même si deux joueurs appuient en même temps.
Pas de NetworkTransform complet sur chaque zombie. Regroupe les ennemis dans des messages compacts (position et rotation compressées, état), à environ 10-15 Hz, avec interpolation chez les clients. Reste sous la taille d'un paquet non fiable, ou découpe.
Arrivée en cours de partie et reconnexion
Un nouveau joueur qui arrive en cours de partie est spectateur, puis apparaît au round suivant avec l'équipement de départ.
Chaque installation possède un identifiant de joueur stable (GUID local). Prévois un argument de lancement pour forcer un autre identifiant et tester plusieurs instances sur le même PC.
Chaque partie possède un matchId unique.
Quand un joueur quitte ou plante, le serveur garde en mémoire son état avec la clé (matchId, playerId) : armes, munitions, améliorations, atouts, points, objets et statistiques.
S'il revient dans la même partie, il réapparaît au round suivant avec tout son état. C'est aussi vrai s'il était à terre. S'il était déjà mort, il suit la règle normale de retour après la mort.
Une nouvelle partie crée un nouveau matchId et efface tous les anciens états. Tout le monde repart de zéro, sans exception. Aucune donnée statique, aucun singleton ni objet persistant ne doit transporter un état d'une partie à l'autre.
Aucune duplication : une arme jetée avant la déconnexion n'est plus dans l'état sauvegardé.
Un objet de quête porté par un joueur qui se déconnecte retourne à un endroit accessible.
Un joueur déconnecté ou en attente ne bloque pas la fin de partie.
Gère le cas où l'ancienne connexion n'a pas encore expiré quand le joueur revient.

Écris des tests automatiques pour ces règles, notamment : reconnexion, nouvelle partie remise à zéro, double achat, double ramassage.

5. Joueurs
Commun
Mêmes armes, mêmes dégâts, même vie et mêmes prix en VR et sur écran plat.
Pas de tir allié, y compris avec les explosifs. Les dégâts sur soi restent réglables dans les données.
Régénération de vie après un délai sans dégât.
À 0 de vie, le joueur est à terre et peut se défendre avec son pistolet. Un allié peut le réanimer. Sans aide, il meurt et revient au round suivant.
Retour après la mort : équipement de départ, points conservés, atouts perdus.
Fin de partie quand plus aucun joueur connecté n'est debout. En solo, prévois un objet de réanimation automatique limité.
Écran plat
Clavier/souris et manette, touches modifiables, changement automatique des icônes selon le périphérique.
Course, saut, accroupi, visée, tir, rechargement, couteau, grenade, interaction, jeter une arme.
Rechargement par touche avec une vraie animation.
VR
Déplacement au joystick uniquement, pas de téléportation.
Anti-nausée : vignette réglable, rotation par paliers ou fluide, vitesse de rotation, direction selon tête ou main, réduction des secousses. Ne force jamais un mouvement de la caméra du joueur VR.
Jeu debout et assis, recalibrage de la taille, choix de la main dominante.
Corps complet visible par soi et par les autres : IK depuis la tête et les mains, jambes animées selon le déplacement. Cache sa propre tête dans sa caméra. Évite les coudes et poignets cassés.
Armes physiques en main, prise à deux mains, étuis à la hanche et dans le dos, munitions sur le torse ou la ceinture.
Rechargement manuel réaliste : éjecter, saisir, insérer, armer la culasse. Gestes adaptés au mécanisme de chaque arme.
Réanimation, achats, construction et caisse utilisables naturellement avec les mains.
Couteau par mouvement réel, avec une vitesse minimale et une limite de cadence pour éviter les dégâts en secouant la main.
Retours haptiques. UI lisible en VR, sur la montre, dans le monde ou via un pointeur. Jamais collée au visage.
Les autres joueurs voient les mouvements de mains et l'arme tenue.
6. Rounds et ennemis
Rounds infinis, avec une fin de quête principale facultative. Après la victoire, les joueurs votent entre terminer et continuer.
Système de file : chaque round a un total de zombies à tuer, mais seul un nombre limité est vivant en même temps. Quand un zombie meurt, un autre peut apparaître.
Valeurs de départ, toutes modifiables dans les données :
vivants maximum : min(64, 24 + 6 × (joueurs - 1)), avec un plafond réglable par l'hôte ;
total du round : (8 + 4 × round + 0,15 × round²) × (1 + 0,5 × (joueurs - 1)) ;
vie : 100 au round 1, +75 par round jusqu'au round 9, puis ×1,1 par round, avec un plafond sûr contre les dépassements numériques.
Apparition par zones ouvertes, jamais sous les yeux ou collé à un joueur. Les zombies trop loin ou bloqués sont replacés sans perdre le compte du round.
Zombies simples dès le début. La part de coureurs augmente avec les rounds.
Manches spéciales toutes les 4 à 6 manches, annoncées par le son et la lumière, avec des animaux zombifiés :
chiens : meute rapide ;
oiseaux : attaques en piqué, avec déplacement aérien sans NavMesh ;
ours : lent, résistant, charge ;
tigre : bondit et contourne ;
au moins deux autres animaux de ton choix : par exemple sangliers, rats, loups ou chevaux de guerre.
Au moins un boss lié à la quête et un mini-boss.
Réutilise les ennemis avec un pool. Répartis les calculs de chemin sur plusieurs frames. Réduis animations et IA à distance.
Localisation des dégâts : tête, torse, membres. Démembrement, avec perte d'une jambe qui fait ramper.
7. Économie et éléments de map

À inclure :

points pour les touches, éliminations, tirs à la tête, réparations et réanimations ;
portes et débris payants ouvrant de nouvelles zones ;
armes et munitions au mur ;
caisse aléatoire qui peut changer d'endroit ;
atouts, avec des noms et effets originaux ;
machine d'amélioration d'armes à plusieurs niveaux ;
électricité à rétablir ;
pièges activables ;
bonus temporaires laissés par les ennemis ;
barricades réparables ;
établi pour fabriquer armes et équipements à partir de pièces ;
grenades et équipements tactiques.

Ajouts proposés :

mortier ou canon utilisable par l'équipe ;
tyrolienne ou téléphérique entre deux zones ;
défis en cours de round avec récompense ;
brouillard et bombardements temporaires ;
marchand mystérieux rare ;
partage de points entre joueurs ;
marqueurs visuels pour signaler un objet ou un danger ;
tableau de scores en fin de partie.

N'utilise aucun nom, logo, son, musique, modèle, texte ou map de Call of Duty. Les mécaniques de genre sont permises ; tout le contenu doit être original.

8. Armes
Équipement de départ et inventaire
Départ : un petit pistolet basique et un couteau.
Dans le menu, chaque joueur compose son équipement parmi plusieurs pistolets et couteaux de départ, différents mais équilibrés. Ce choix est enregistré localement. Ce n'est pas une progression.
Deux emplacements d'arme (trois avec un atout), plus couteau et grenades. Le pistolet de départ occupe un emplacement.
Les autres armes viennent des murs, de la caisse, de la fabrication, des quêtes ou d'un autre joueur.
Échange
Un joueur peut jeter une arme et un autre la ramasser, avec ses munitions et ses améliorations.
Une arme au sol disparaît après 30 secondes, calculées par le serveur. La ramasser annule le délai ; la rejeter en lance un nouveau. Un effet visuel prévient dans les 5 dernières secondes.
Les objets de quête ne sont pas concernés.
Les 80 armes

80 au total, équipement de départ compris :

Catégorie	Nombre	Contenu
Classiques	40	dont 6 pistolets et 6 couteaux de départ ; armes de 1915 et armes modernes
Fantaisistes	14	créations absurdes ou magiques
Futuristes	14	énergie, plasma, électricité, gravité
Spéciales	12	armes uniques de caisse, fabrication, quête ou boss

Ne code pas 80 systèmes. Construis environ dix mécanismes réutilisables, puis des données :

chargeur amovible, revolver, pompe/cartouche par cartouche, verrou et lame-chargeur, canon basculant, bande, lance-roquettes/grenades, cellule d'énergie, arc/arbalète, mêlée.

Chaque arme est un ScriptableObject : identifiant stable, nom, catégorie, mécanisme, dégâts, cadence, portée, recul, dispersion, munitions, prix, probabilité dans la caisse, améliorations, effets, prefab, sons et points de prise VR. Les armes doivent se distinguer par leur comportement, pas seulement par leurs chiffres.

Commence par créer docs/WEAPONS.md avec la liste complète des 80 armes et leur rôle. Utilise des noms historiques pour les armes d'époque et des noms inventés pour les autres.

Ajoute un validateur qui signale les identifiants en double, références absentes, valeurs incohérentes et armes impossibles à obtenir. Ajoute aussi une salle de test contenant toutes les armes.

9. Première map : Çanakkale, 1915

Propose d'abord un plan dans docs/MAP_CANAKKALE.md, avec un schéma des zones, le parcours, les prix, les points d'apparition et les étapes de quête.

Direction :

plage de débarquement et épaves, tranchées, hôpital de campagne, village en ruine, fort côtier, batterie d'artillerie, tunnels, dépôt de munitions, rive avec mines navales ;
nuit, brouillard, pluie, fusées éclairantes, tirs lointains, projecteurs sur le détroit ;
boucles de circulation pour regrouper et contourner les zombies, avec des goulots risqués ;
zone de départ praticable à 1 joueur comme à 8.

Quête principale originale, en plusieurs étapes coopératives, faisable seul. Pistes : rétablir le courant du fort, retrouver des pièces, poser des mines, porter un obus jusqu'à la batterie, couler un cuirassé maudit, affronter le boss. Ajoute au moins deux quêtes secondaires cachées.

C'est une vraie bataille et un lieu de mémoire. Fais une fiction respectueuse : pas de soldats réels nommés, pas de profanation de tombes ou de monuments existants, pas de propagande contre un peuple. Les zombies viennent de toutes les armées, transformés par la même malédiction.

10. Graphismes, son et performances
Réglages en direct

Tous les réglages graphiques changent pendant la partie, sans redémarrer, sans recharger la map et sans déconnecter. Ils sont locaux à chaque joueur.

Préréglages : Low poly / Performance, Moyen, Réaliste, Personnalisé.
Le même contenu sert à tous : niveaux de détail, matériaux simplifiés et textures réduites. Ne crée pas trois jeux complets d'assets.
Réglages séparés : échelle de rendu, ombres, textures, distance, brouillard, post-traitement, particules, cadavres, gore, limite de FPS, champ de vision sur écran plat.
La qualité ne change jamais collisions, dégâts, nombre d'ennemis ni visibilité importante. Un brouillard de gameplay reste comparable chez tous.
Sauvegarde séparée pour VR et écran plat.
Bouton de retour à un réglage sûr.
Objectifs
VR : 90 FPS visés, 72 FPS minimum sur le préréglage Performance.
Écran plat : 60 FPS minimum sur un PC moyen avec le préréglage Performance.
Mesure avec 8 joueurs simulés et 64 ennemis. Donne le matériel et les chiffres réels. L'hôte porte aussi l'IA : mesure son cas séparément.
Pas d'allocations mémoire régulières pendant le combat. Pools pour ennemis, projectiles, impacts, sang, sons et cadavres.
Single Pass Instanced en VR. Vérifie que chaque shader et effet s'affiche dans les deux yeux.
Ambiance
Gore : sang, démembrement, restes limités dans le temps, option réduite.
Son spatial : zombies derrière soi, tirs, pluie, artillerie. Musique qui monte selon le round.
Volumes séparés et sous-titres français.
Assets

J'utiliserai des assets de l'Asset Store ou libres. Tu ne peux pas les acheter.

Fais fonctionner chaque système avec des modèles temporaires simples et lisibles.
Sépare logique et visuel : remplacer un modèle ne doit pas casser l'arme ou l'ennemi.
Dans docs/ASSETS.md, indique type, quantité, format, squelette, animations nécessaires, priorité et licence à vérifier.
N'extrais rien d'autres jeux et n'ajoute aucun fichier dont la licence est inconnue.
11. Préparer l'éditeur (V2)

La map de la V1 doit déjà utiliser le futur format. Elle ne doit pas être une scène Unity spéciale impossible à recréer dans l'éditeur.

À faire dès la V1 :

MapDefinition sérialisable en JSON, avec un numéro de version : pièces sur grille, rotations, zones, portes, points d'apparition, objets, lumières, quêtes et réglages ;
catalogue de pièces avec identifiants stables ;
chargement de la map et construction du NavMesh pendant l'exécution ;
éclairage qui fonctionne sans précalcul, avec un nombre limité de lumières et d'ombres ;
logique générique « Quand → Si → Alors », exécutée par le serveur, utilisée par la quête de la V1 ;
validateur de map : départ présent, zones accessibles, identifiants valides, quête réalisable.

Prévu pour la V2, sans le coder maintenant :

éditeur intégré au jeu, sur écran plat, utilisable sans connaissance technique et sans Unity ;
pose sur grille, annuler/rétablir, copier/coller, modèles de salles prêts à l'emploi ;
création de maps et de quêtes ;
logique en phrases, par exemple : « Quand le levier est activé, si le courant est allumé, alors ouvrir la porte » ;
import d'images et de sons ;
création à plusieurs en même temps ;
bouton « Tester » en un clic ;
partage par un fichier unique contenant la map, les images et les sons ;
limites de taille et de nombre, protection contre les fichiers piégés, aucun code exécutable dans une map.

Une map absente chez un joueur affiche son nom et sa version, avec l'indication de demander le fichier à l'hôte.

12. Phases

Chaque phase se termine par : compilation sans erreur, tests automatiques réussis, build Windows lancé, documents à jour, commit et liste de tests manuels.

Phase 0 - Fondations. Inspection, packages, documents, structure, scripts de génération, build automatique, menu minimal. Validé si : le build se lance et revient proprement au bureau.

Phase 1 - Jouer ensemble. Hébergement, connexion IP + port, joueur écran plat, joueur VR, corps IK simple, choix du mode. Validé si : un joueur VR et un joueur écran plat se voient et bougent ensemble depuis deux réseaux différents.

Phase 2 - Première boucle de jeu. Petite map de test au format MapDefinition, 2 armes dont le rechargement VR manuel, un zombie, rounds, points, à terre, réanimation, fin de partie. Test de charge à 64 ennemis. Validé si : une partie complète est jouable et relançable, de manière stable.

Phase 3 - Robustesse réseau. Arrivée en cours, reconnexion, remise à zéro, objets au sol, latence et perte de paquets simulées. Validé si : tous les cas de la section 4 passent.

Phase 4 - Économie. Tous les éléments de la section 7, moteur « Quand/Si/Alors ». Validé si : chaque élément marche en VR, au clavier et à la manette.

Phase 5 - Arsenal. Un exemple complet par mécanisme, validation de ma part, puis production des 80 armes par lots. Validé si : les 80 passent le validateur et sont utilisables dans la salle de test.

Phase 6 - Bestiaire. Coureurs, animaux, manches spéciales, mini-boss, boss. Validé si : aucun ennemi ne bloque un round.

Phase 7 - Çanakkale. Map complète, quête principale, quêtes secondaires, fin et mode infini. Validé si : la quête est terminable seul et en groupe, y compris après une reconnexion.

Phase 8 - Finition V1. Réglages graphiques en direct, audio, gore, tutoriel court VR et écran plat, optimisation, correction des bugs, guide d'hébergement en français. Validé si : une partie de 2 heures à plusieurs tourne sans plantage ni fuite mémoire notable.

Phase 9 - Éditeur V2. Uniquement après mon accord. Commence alors par me proposer un plan et des écrans.

13. Points à ne pas oublier
Minecraft Java et Terraria utilisent TCP, alors que ce jeu utilise UDP. Mets-le clairement dans le guide d'hébergement, avec le pare-feu Windows.
Certaines box ne permettent pas de se connecter à sa propre IP publique depuis chez soi. Explique comment tester en local, puis depuis un autre réseau.
Utilise le simulateur XR pour les tests possibles sans casque, mais ne considère jamais le confort VR ou le rechargement comme validés sans mon essai.
Teste avec plusieurs instances sur le même PC, chacune avec son identifiant.
14. Commence maintenant
Inspecte le projet et l'environnement.
Crée les documents de la section 2.
Présente-moi en moins d'une page l'architecture, les principaux risques et les éventuelles questions réellement bloquantes.
S'il n'y a pas de question bloquante, réalise la phase 0, puis arrête-toi pour mes tests.
