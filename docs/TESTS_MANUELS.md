# Tests manuels

## Phase 3, armes au sol
1. Écran plat, avec deux armes : jette celle en main (X, ou croix du bas à la manette). Elle vole devant toi et reste au sol.
2. Regarde-la et ramasse-la (E). Tes munitions doivent être les mêmes. Laisse-en une 30 s : elle clignote, puis disparaît.
3. À plusieurs : jette une arme, un ami la ramasse. Essayez aussi de la prendre en même temps : un seul doit l'avoir.
4. À plusieurs : jette une arme puis quitte aussitôt. Elle reste au sol, et tu ne l'as plus en revenant.
5. En VR : lance l'arme d'un geste vif vers l'avant en lâchant la poignée (ou en serrant la poignée si l'arme reste en main toute
   seule). Un lâcher calme, ou vers ton corps, doit la ranger comme avant. Dis-moi si tu la jettes sans le vouloir.
6. En VR : baisse la main au-dessus d'une arme au sol, sans toucher le sol, et serre la poignée.

## Phases 1 et 2
Programme : `Builds/Windows/ZombieSurvivor.exe`. À me dire à chaque fois : le numéro de l'étape et ce que tu as vu.

### A. Seul, sur écran plat
1. « Jouer seul ». Tu pars avec un pistolet et un couteau. Tue les zombies du premier round.
2. Vise la tête, tire, recharge (R), donne un coup de couteau (V). Regarde tes mains : elles doivent bien tenir l'arme.
3. Au mur éclairé, achète le Mauser (E, 750 points). Vise : la mire doit être dégagée. Une balle traverse plusieurs zombies.
   Appuie sur R juste après un tir, pendant que la main manœuvre le verrou : il doit se recharger.
4. Ouvre la porte de débris (750 points), descends dans la tranchée et remonte par la rampe, sans accrocher.
5. Essaie de sortir de la map en sautant sur les caisses, la charrette et la barque.
6. Échap : le jeu s'arrête. Change la sensibilité et une touche dans « Options ». Reprends.
   Essaie aussi « Multijoueur », « Zombies en même temps, au plus ».
7. Laisse-toi mordre : l'écran rougit, la vie remonte si tu t'éloignes. À terre, tu peux encore tirer au pistolet.
   Un zombie ne doit jamais te toucher à travers un mur ou la porte fermée, ni apparaître sous tes yeux.
8. Perds la partie, puis « Rejouer » : tout repart de zéro.
9. Joue avec une manette : les touches affichées doivent changer. Au clavier AZERTY, « Avancer » doit afficher Z.
10. Écoute les tirs, les râles, les pas et l'ambiance. Note ce qui sonne faux ou trop fort.

### B. À plusieurs
1. Sur le même PC : lance le jeu deux fois, la seconde avec `-playerId joueur2`. L'un crée la partie, l'autre rejoint `127.0.0.1`.
   Windows demande d'autoriser le jeu dans le pare-feu la première fois : accepte pour les réseaux privés.
2. Regarde l'autre joueur marcher, courir, s'accroupir et recharger. Ses pieds ne doivent pas glisser.
3. L'un tombe, l'autre le relève (maintenir E près de lui). S'il meurt, il revient au round suivant.
4. L'invité quitte puis revient : il retrouve ses points et ses armes au round suivant, et l'hôte le voit bouger.
5. L'hôte quitte : l'invité revient au menu avec un message.
6. Depuis un autre réseau : ouvre le port 7777 en UDP sur ta box vers le PC hôte. L'ami rejoint ton adresse IP publique.
7. Commence seul, puis Échap et « Ouvrir aux amis » : un ami doit pouvoir entrer.

### C. En VR
Lance Link, Air Link, Steam Link ou Virtual Desktop, puis choisis « Passer en VR » et mets le casque.
1. Le sol et ta hauteur semblent-ils justes ? Sinon : Options, « Régler ma hauteur ».
2. Prends le pistolet à ta hanche et vise : le canon doit pointer là où ta main pointe.
3. Recharge le pistolet : éjecte le chargeur, prends-en un à la ceinture, insère-le, tire la glissière.
4. Achète le Mauser au mur, tiens-le à deux mains, tire. Recharge : verrou, lame-chargeur, pousser, refermer.
5. Prends le couteau sur ta poitrine et frappe. Un vrai coup blesse, un petit mouvement non.
6. Marche, cours et tourne pendant cinq minutes. Note si tu as la nausée et essaie les bords assombris.
7. Passe la tête dans un mur : l'image devient noire, puis revient.
8. Essaie « gaucher » et « assis ». Mets « Secousses » à 0 % : l'arme ne recule plus dans ta main.
9. Un joueur VR et un joueur sur écran plat : chacun doit voir la tête et les mains de l'autre bouger.
10. Reviens sur écran plat en pleine partie, puis repasse en VR. Sur écran plat, tu dois garder l'arme que tu tenais.
11. Menus dans le casque : vise un bouton avec chaque main et tire la gâchette. Tape une adresse avec le clavier affiché.
12. Regarde le dos de ta main libre : points, vie, munitions et round doivent être faciles à lire.
13. Ferme un œil puis l'autre devant le menu et la montre : l'image doit être nette des deux côtés.

## Phase 0
Programme : `Builds/Windows/ZombieSurvivor.exe`

### Sur écran plat
1. Lance le programme. Le menu « ZOMBIE SURVIVOR » s'affiche, avec « Mode écran plat ».
2. Vérifie que ni Meta Quest Link ni SteamVR ne s'ouvre au lancement.
3. Parcours les deux boutons à la souris, puis au clavier (flèches et Entrée), puis à la manette.
4. Sans casque branché, choisis « Passer en VR ». Le message « Aucun casque VR détecté… » s'affiche et le menu reste utilisable.
5. Choisis « Quitter ». La fenêtre se ferme et `ZombieSurvivor` disparaît du Gestionnaire des tâches.

### Avec le casque
Écrit avant les phases 1 et 2. Le menu s'affiche maintenant dans le casque : si la partie C ci-dessus passe, celle-ci aussi.
1. Branche le Quest et lance Link, Air Link, Steam Link ou Virtual Desktop.
2. Lance le jeu, puis choisis « Passer en VR » sur l'écran du PC.
3. Dans le casque : un mur de sacs de sable éclairé par une lanterne, des poteaux, du brouillard.
4. Tourne la tête et déplace-toi un peu : l'image suit sans retard, et le sol est à la bonne hauteur.
5. Ferme un œil puis l'autre : le décor est visible des deux côtés.
6. Sur le PC, choisis « Revenir sur écran plat », puis encore « Passer en VR », puis « Quitter ».

À me dire : le casque et le mode de liaison utilisés, et le numéro de l'étape qui pose problème.
Journal : `%USERPROFILE%\AppData\LocalLow\Akrealities\ZombieSurvivor\Player.log`
