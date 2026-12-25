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

## Prévu, à confirmer lors de la phase concernée
- **Ennemis** : un gestionnaire unique côté serveur et des messages compacts non fiables, sans `NetworkObject` par zombie.
- **État de partie** : un objet `Partie` créé avec un nouveau `matchId` puis jeté en entier, pour rendre la remise à zéro sûre.
- **Transactions** : chaque achat ou ramassage passe par le serveur, qui les traite un par un avec un identifiant de demande.
- **Maps** : un seul chemin de chargement, JSON vers pièces du catalogue, pour Çanakkale comme pour les maps de la V2.
