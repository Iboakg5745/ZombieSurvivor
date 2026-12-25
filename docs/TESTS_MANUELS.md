# Tests manuels

## Phase 0
Programme : `Builds/Windows/ZombieSurvivor.exe`

### Sur écran plat
1. Lance le programme. Le menu « ZOMBIE SURVIVOR » s'affiche, avec « Mode écran plat ».
2. Vérifie que ni Meta Quest Link ni SteamVR ne s'ouvre au lancement.
3. Parcours les deux boutons à la souris, puis au clavier (flèches et Entrée), puis à la manette.
4. Sans casque branché, choisis « Passer en VR ». Le message « Aucun casque VR détecté… » s'affiche et le menu reste utilisable.
5. Choisis « Quitter ». La fenêtre se ferme et `ZombieSurvivor` disparaît du Gestionnaire des tâches.

### Avec le casque
Le menu n'est pas encore affiché dans le casque : c'est prévu en phase 1.
1. Branche le Quest et lance Link, Air Link, Steam Link ou Virtual Desktop.
2. Lance le jeu, puis choisis « Passer en VR » sur l'écran du PC.
3. Dans le casque : un mur de sacs de sable éclairé par une lanterne, des poteaux, du brouillard.
4. Tourne la tête et déplace-toi un peu : l'image suit sans retard, et le sol est à la bonne hauteur.
5. Ferme un œil puis l'autre : le décor est visible des deux côtés.
6. Sur le PC, choisis « Revenir sur écran plat », puis encore « Passer en VR », puis « Quitter ».

À me dire : le casque et le mode de liaison utilisés, et le numéro de l'étape qui pose problème.
Journal : `%USERPROFILE%\AppData\LocalLow\Akrealities\ZombieSurvivor\Player.log`
