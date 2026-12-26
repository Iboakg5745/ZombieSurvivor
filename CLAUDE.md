# ZombieSurvivor

FPS zombie coopératif, 1 à 8 joueurs, VR (Quest 3/3S en PC VR) et écran plat, Çanakkale 1915.
Unity 6000.7.1f1 (6.7 LTS), URP, Windows 64 bits. Répondre et écrire l'interface en français.

Nouvelle session : lire `docs/PROGRESS.md`, puis la partie utile de `docs/SPEC.md`.
Documents : `PLAN`, `PROGRESS`, `DECISIONS`, `ASSETS`, `TESTS_MANUELS` dans `docs/`.

## Règles
- Une phase à la fois. En fin de phase : compilation, tests, build lancé, docs, commit, tests manuels, puis arrêt.
- Chaque version jouable est poussée sur `origin`. Aucun autre envoi en ligne sans accord.
- Toujours distinguer « compile », « tests automatiques réussis », « à tester par l'utilisateur en VR ».
- Pas de TODO caché ni de fonction vide présentée comme terminée.
- Ne pas écrire à la main le YAML des scènes et prefabs : passer par `Tools/Projet/...`. Les générateurs
  sont relançables et refusent d'écraser un fichier modifié à la main (`RegistreGeneration`).
- Lire les versions et API dans `Library/PackageCache`, jamais de mémoire.
- Aucun contenu de Call of Duty. Aucun fichier dont la licence est inconnue.
- V2 (éditeur de maps) : pas de code avant accord.

## Pièges
- Le rechargement de domaine est désactivé en Play Mode : les champs statiques survivent d'une partie à
  l'autre. Pas d'état de partie en statique.
- OpenXR démarre seulement par `SessionVr`. `DemarrageSansVr` retire la pré-initialisation VR de `boot.config`.
- Une MonoBehaviour par fichier, du même nom que la classe.
- Ne pas lancer de build pendant des tests PlayMode : il les interrompt.

## Architecture
Code dans `Assets/_Projet`, un assembly par domaine, dépendances vers le bas uniquement :

| Assembly | Rôle |
|---|---|
| `ZombieSurvivor.Coeur` | arguments, identité, options, tampons de messages, pose d'un joueur, volumes de touche |
| `ZombieSurvivor.Rendu` | niveaux de qualité appliqués à URP, caméra-corps, brouillard, exposition |
| `ZombieSurvivor.VR` | démarrage et arrêt d'OpenXR |
| `ZombieSurvivor.Armes` | données et mécanique des armes, effets, sons |
| `ZombieSurvivor.Maps` | fichier de map, catalogue de pièces, chargement, NavMesh, validateur |
| `ZombieSurvivor.Reseau` | connexion UDP ; seul à connaître Netcode for GameObjects |
| `ZombieSurvivor.Ennemis` | simulation chez l'hôte, corps et animations |
| `ZombieSurvivor.Partie` | `ServeurPartie` (règles) et `ClientPartie` (état reçu), en C# pur ; affichage des ennemis |
| `ZombieSurvivor.Joueur` | joueur local, écran plat et VR, corps, commandes |
| `ZombieSurvivor.Jeu` | `MaitreDuJeu` : créer, rejoindre, relancer, quitter ; robot d'essai |
| `ZombieSurvivor.Interface` | menus et affichage en jeu (UI Toolkit) |
| `ZombieSurvivor.Editeur` | configuration, générateurs, build |
| `ZombieSurvivor.Tests.EditMode` / `.PlayMode` | tests |

Une partie = un `ServeurPartie` + un objet racine « Partie », jetés ensemble. Le solo utilise le même serveur, relié en mémoire.

## Commandes
Éditeur ouvert (ajouter `--project-path .` si plusieurs éditeurs sont ouverts) :
```
unity command script recompile            # puis : script recompile_status
unity command test run --mode editor --filter ZombieSurvivor.Tests.EditMode --filter-type Assembly
unity command test run --mode playmode --async-tests true --filter ZombieSurvivor.Tests.PlayMode --filter-type Assembly
unity command test status
unity command editor invoke_menu --help   # menus Tools/Projet/...
```
Si le Play Mode reste figé à l'image 1 (éditeur sans focus ou session verrouillée) :
`unity command editor set_auto_tick`, puis répéter `unity command script eval 'UnityEditor.EditorApplication.Step();'`.

Éditeur fermé : `unity test . --mode EditMode` et
`unity build . --target StandaloneWindows64 --execute-method ZombieSurvivor.Editeur.ConstructeurBuild.Windows`.
Si le projet est verrouillé, demander de fermer Unity. Ne jamais tuer le processus.

Build : `Builds/Windows/ZombieSurvivor.exe`. Arguments :
- `-playerId joueur2` : autre identité, pour lancer plusieurs instances ;
- `-testDemarrage [-testVr] [-capture fichier.png]` : contrôle automatique, code de sortie 0 ou 1 ;
- `-robot [passif]` : partie jouée par un robot, avec `-heberger [port] -joueurs N` ou `-rejoindre ip:port`, `-duree s`,
  `-rapport fichier.json`, `-relance s`, `-charge ennemis`, `-imagesLibres` (sans attendre l'écran), `-latence ms`,
  `-perte %`, `-pseudo nom` ;
- `-points [N]` (20 000 sans nombre) et `-evenements` (défi, marchand, brouillard ou obus à chaque round, bonus fréquents) : pour
  essayer vite toute l'économie. Valent chez celui qui crée la partie ;
- `-logFile chemin`, `-screen-fullscreen 0 -screen-width 1280 -screen-height 720` (Unity).
