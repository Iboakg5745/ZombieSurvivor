# Avancement

Mis à jour le 2026-12-25. **Phase 0 terminée côté développement, en attente des tests de l'utilisateur.**

## Fait
- Projet configuré, packages installés, OpenXR prêt mais jamais démarré sans demande.
- Menu minimal : passage en VR et retour, sortie du jeu, version, identité du joueur.
- Identité stable par installation, avec `-playerId` pour lancer plusieurs instances.
- Menus d'éditeur `Tools/Projet` : configurer le projet, générer la scène du menu, construire le build.

## Vérifié automatiquement
- Compilation sans erreur, 18 tests EditMode et 1 test PlayMode réussis, dans l'éditeur ouvert (pas en batchmode).
- Build Windows (147 Mo) : trois instances lancées en même temps, dont une avec une autre identité. Toutes
  se ferment avec le code 0 et sans erreur.
- Sur écran plat, le build ne contacte pas le runtime VR et n'ouvre aucun port en écoute.
  Il établit une connexion HTTPS sortante au lancement, probablement les statistiques du moteur Unity (non confirmé).
- VR sans casque : le message s'affiche et le jeu reste sur écran plat.

## Pas vérifié
- La VR avec un vrai casque : affichage, deux yeux, hauteur, retour sur écran plat.
- Les boutons à la souris, au clavier et à la manette : les tests appellent directement leurs actions.
- Le build sur un autre PC.

## Limites connues
- En VR, le menu reste sur l'écran du PC. Le menu dans le casque arrive en phase 1.
- Si le casque se déconnecte pendant la VR, rien ne le signale encore (phase 1).
- Héberger et rejoindre n'existent pas encore : aucun bouton ne le laisse croire.
- Le modèle Unity a laissé `Assets/Scenes/SampleScene.unity`, `Assets/TutorialInfo` et `Assets/Readme.asset`.
  Ils ne sont pas dans le build ; suppression possible avec l'accord de l'utilisateur.

## Bloqué
- Le premier push sur `origin` est refusé : quota Git LFS du compte GitHub dépassé. Rien n'est en ligne.
  Un seul fichier est en cause, l'icône `URP.png` du modèle Unity. Le même blocage reviendra avec les vrais assets.

## Prochaine action
Débloquer le push selon le choix de l'utilisateur. Attendre le retour sur `docs/TESTS_MANUELS.md`, corriger si besoin, puis phase 1 (hébergement et connexion).
