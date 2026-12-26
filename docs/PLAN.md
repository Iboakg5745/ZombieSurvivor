# Plan

Le détail des règles est dans `SPEC.md`. Chaque phase se termine par : compilation sans erreur, tests
automatiques réussis, build Windows lancé, documents à jour, commit, push, liste de tests manuels.

## Phase 0 - Fondations
- [x] Inspection, version d'Unity confirmée, packages, Git et LFS
- [x] Documents, assemblies, configuration et génération par script
- [x] Menu minimal, OpenXR démarré à la demande, build et contrôle automatique du build

**Validé si** le build se lance et revient proprement au bureau (à confirmer par l'utilisateur).

## Phase 1 - Jouer ensemble
- [x] Service réseau : héberger, rejoindre (pseudo, IP ou nom, port), quitter, messages d'erreur
- [x] Contrôle à la connexion : version du jeu, partie pleine, partie fermée
- [x] Partie solo = hôte fermé, puis « Ouvrir aux amis »
- [x] Joueur écran plat : déplacement, saut, accroupi, course, clavier/souris et manette
- [x] Joueur VR : tête, mains, joystick, rotation, taille ; menu utilisable dans le casque
- [x] Corps IK simple, visible par les autres
- [x] Tests à plusieurs instances et au simulateur XR

**Validé si** un joueur VR et un joueur écran plat se voient et bougent ensemble depuis deux réseaux différents
(à confirmer par l'utilisateur).

## Phase 2 - Première boucle de jeu
- [x] `MapDefinition` JSON versionnée, catalogue de pièces, chargement et NavMesh à l'exécution, validateur
- [x] Deux armes (chargeur amovible et verrou), rechargement VR manuel, tir validé par le serveur
- [x] Un zombie, messages compacts à 10-15 Hz, pool, rounds, points
- [x] À terre, réanimation, mort, fin de partie, relance
- [x] Mesure à 64 ennemis et 8 joueurs simulés, hôte et client séparés

**Validé si** une partie complète est jouable et relançable, de manière stable (à confirmer par l'utilisateur).

## Phase 3 - Robustesse réseau
- [x] Arrivée en cours, spectateur, reconnexion par (matchId, playerId), ancienne connexion non expirée
- [x] Remise à zéro complète à chaque nouvelle partie
- [x] Objets au sol : 30 s côté serveur, sans duplication
- [x] Latence et perte de paquets simulées
- [x] Tests automatiques : reconnexion, remise à zéro, double achat, double ramassage

**Validé si** tous les cas de la section 4 passent.

## Phase 4 - Économie
- [x] Moteur « Quand → Si → Alors » côté serveur
- [x] Tous les éléments de la section 7

**Validé si** chaque élément marche en VR, au clavier et à la manette (à confirmer par l'utilisateur).

## Phase 5 - Arsenal
- [ ] `docs/WEAPONS.md` : les 80 armes et leur rôle, avant toute production
- [ ] Un exemple complet par mécanisme, **puis arrêt pour validation**
- [ ] Production par lots, validateur, salle de test

**Validé si** les 80 passent le validateur et sont utilisables dans la salle de test.

## Phase 6 - Bestiaire
- [ ] Coureurs, démembrement, animaux, manches spéciales, mini-boss, boss

**Validé si** aucun ennemi ne bloque un round.

## Phase 7 - Çanakkale
- [ ] `docs/MAP_CANAKKALE.md` : zones, parcours, prix, apparitions, quêtes, avant la construction
- [ ] Map complète, quête principale, deux quêtes secondaires, mode infini

**Validé si** la quête est terminable seul et en groupe, y compris après une reconnexion.

## Phase 8 - Finition V1
- [ ] Réglages graphiques en direct, audio, gore, tutoriels, optimisation, guide d'hébergement

**Validé si** une partie de 2 heures à plusieurs tourne sans plantage ni fuite mémoire notable.

## Phase 9 - Éditeur V2
Uniquement après accord. Commence par un plan et des écrans.
