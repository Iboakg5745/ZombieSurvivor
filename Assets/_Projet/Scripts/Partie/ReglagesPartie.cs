using System;
using UnityEngine;

namespace ZombieSurvivor.Partie
{
    /// <summary>
    /// Tous les chiffres des règles du jeu, à régler dans l'inspecteur. Le serveur les applique ;
    /// les joueurs en lisent quelques-uns pour l'affichage.
    /// </summary>
    [CreateAssetMenu(menuName = "Projet/Réglages de partie", fileName = "ReglagesPartie")]
    public sealed class ReglagesPartie : ScriptableObject
    {
        [Header("Joueurs")]
        [Range(1, 8)] public int joueursMaximum = 8;
        [Min(1)] public int vie = 100;
        [Tooltip("Secondes sans dégât avant que la vie remonte.")]
        [Min(0f)] public float delaiRegeneration = 5f;
        [Min(1f)] public float regenerationParSeconde = 30f;
        [Tooltip("Vie qui remonte à la fois : chaque pas part sur le réseau.")]
        [Min(1)] public int pasRegeneration = 6;

        [Header("À terre")]
        [Tooltip("Secondes avant de mourir sans aide.")]
        [Min(1f)] public float dureeAgonie = 40f;
        [Min(0.1f)] public float dureeReanimation = 3.5f;
        [Tooltip("Distance maximale entre les deux joueurs, en mètres.")]
        [Min(0.5f)] public float porteeReanimation = 2f;
        [Min(1)] public int vieApresReanimation = 60;
        [Tooltip("Joueur seul : nombre de fois où il se relève sans aide.")]
        [Min(0)] public int reanimationsSeul = 2;
        [Min(0.1f)] public float delaiReanimationSeul = 6f;
        [Tooltip("Secondes sans dégât possible après s'être relevé : les zombies sont souvent encore autour.")]
        [Min(0f)] public float protectionReleve = 2f;

        [Header("Points")]
        [Min(0)] public int pointsDepart = 500;
        [Min(0)] public int pointsTouche = 8;
        [Min(0)] public int pointsElimination = 50;
        [Min(0)] public int pointsTete = 40;
        [Min(0)] public int pointsCouteau = 70;
        [Min(0)] public int pointsReanimation = 100;

        [Header("Rounds")]
        [Tooltip("Secondes avant le premier round.")]
        [Min(0f)] public float attentePremiere = 8f;
        [Tooltip("Secondes entre deux rounds.")]
        [Min(0f)] public float attenteEntre = 10f;
        public float totalBase = 8f;
        public float totalParRound = 4f;
        public float totalCarre = 0.15f;
        [Tooltip("Part ajoutée au total pour chaque joueur après le premier.")]
        public float totalParJoueur = 0.5f;

        [Header("Ennemis vivants en même temps")]
        [Range(1, 64)] public int vivantsBase = 24;
        [Range(0, 64)] public int vivantsParJoueur = 6;
        [Tooltip("Plafond réglable par l'hôte selon son PC.")]
        [Range(1, 64)] public int vivantsPlafond = 64;

        [Header("Vie des ennemis")]
        public float vieBase = 100f;
        public float vieParRound = 75f;
        [Tooltip("Dernier round où la vie augmente d'un nombre fixe. Ensuite, elle est multipliée.")]
        [Min(1)] public int roundPalier = 9;
        [Min(1f)] public float vieFacteur = 1.1f;
        [Tooltip("Vie maximale : garde les calculs sûrs aux rounds très élevés.")]
        public float viePlafond = 1000000f;

        [Header("Apparitions")]
        [Tooltip("Secondes entre deux apparitions au round 1.")]
        [Min(0.05f)] public float intervalle = 2f;
        [Range(0.5f, 1f)] public float intervalleFacteur = 0.93f;
        [Min(0.02f)] public float intervalleMinimum = 0.2f;
        [Tooltip("Jamais plus près d'un joueur, en mètres.")]
        [Min(0f)] public float distanceMinimale = 9f;
        [Tooltip("Trajet maximal jusqu'au joueur le plus proche, en mètres.")]
        [Min(1f)] public float trajetMaximal = 60f;
        [Tooltip("Un ennemi plus loin que cela de tous les joueurs réapparaît ailleurs.")]
        [Min(1f)] public float distanceAbandon = 55f;
        [Tooltip("Secondes sans avancer avant de réapparaître ailleurs.")]
        [Min(1f)] public float delaiBlocage = 10f;

        [Header("Coureurs")]
        [Min(1)] public int premierRoundCoureurs = 3;
        [Range(0f, 1f)] public float coureursParRound = 0.08f;
        [Range(0f, 1f)] public float coureursMaximum = 0.85f;

        [Header("Couteau")]
        [Min(0f)] public float degatsCouteau = 160f;
        [Tooltip("Secondes entre deux coups, aussi en VR : secouer la main ne sert à rien.")]
        [Min(0.05f)] public float intervalleCouteau = 0.6f;
        [Tooltip("Distance maximale entre le joueur et l'ennemi, en mètres.")]
        [Min(0.5f)] public float porteeCouteau = 1.9f;

        [Header("Armes au sol")]
        [Tooltip("Secondes avant qu'une arme jetée disparaisse.")]
        [Min(1f)] public float dureeAuSol = 30f;
        [Tooltip("Elle clignote pendant ces dernières secondes.")]
        [Min(0f)] public float alerteAuSol = 5f;

        [Header("Atouts, dans l'ordre de l'énumération Atout")]
        public ReglageAtout[] atouts =
        {
            new() { id = "the-noir", nom = "Thé noir du front", effet = "La vie remonte plus tôt et plus vite", prix = 2000, couleur = new Color(0.75f, 0.35f, 0.12f) },
            new() { id = "cuirasse", nom = "Cuirasse de tranchée", effet = "Beaucoup plus de vie", prix = 2500, couleur = new Color(0.45f, 0.6f, 0.75f) },
            new() { id = "semelles", nom = "Semelles de contrebande", effet = "Course plus rapide", prix = 2000, couleur = new Color(0.95f, 0.8f, 0.25f) },
            new() { id = "doigts-agiles", nom = "Doigts agiles", effet = "Rechargement plus rapide", prix = 3000, couleur = new Color(0.35f, 0.8f, 0.4f) },
            new() { id = "sacoche", nom = "Sacoche du passeur", effet = "Une troisième arme", prix = 4000, couleur = new Color(0.65f, 0.4f, 0.85f) },
            new() { id = "oeil-bleu", nom = "Œil bleu", effet = "Tirs à la tête plus forts", prix = 2000, couleur = new Color(0.2f, 0.5f, 1f) },
            new() { id = "fiole", nom = "Fiole de sursis", effet = "Réanime deux fois plus vite, un sursis de plus en solo", prix = 1500, couleur = new Color(0.3f, 0.9f, 0.85f) },
            new() { id = "gilet", nom = "Gilet du démineur", effet = "Aucune explosion ne te blesse, deux grenades de plus", prix = 2000, couleur = new Color(0.9f, 0.3f, 0.25f) }
        };
        [Tooltip("Atouts qu'un joueur peut porter à la fois.")]
        [Range(1, 8)] public int atoutsMaximum = 4;
        [Min(1)] public int vieCuirasse = 175;
        [Tooltip("Vitesse à laquelle la vie remonte avec le thé noir, et part de l'attente qui reste.")]
        [Min(1f)] public float regenerationThe = 1.8f;
        [Range(0f, 1f)] public float attenteThe = 0.5f;
        [Min(1f)] public float courseSemelles = 1.15f;
        [Tooltip("Vitesse des gestes de rechargement sur écran plat.")]
        [Min(1f)] public float gestesAgiles = 1.6f;
        [Min(1f)] public float teteOeilBleu = 1.5f;
        [Range(0.1f, 1f)] public float reanimationFiole = 0.5f;
        [Min(0)] public int grenadesGilet = 2;

        [Header("Caisse surprise")]
        [Min(0)] public int prixCaisse = 950;
        [Min(0.1f)] public float dureeTirage = 3f;
        [Tooltip("Secondes pour prendre l'arme proposée.")]
        [Min(1f)] public float dureeOffre = 12f;
        [Tooltip("Tirages sûrs au même endroit avant que la caisse puisse partir.")]
        [Min(0)] public int tiragesSurs = 3;
        [Range(0f, 1f)] public float chanceDepart = 0.25f;
        [Min(0f)] public float dureeDepart = 4f;
        [Tooltip("Chance que l'arme soit déjà améliorée au niveau 1, puis au niveau 2.")]
        public Vector2 chancesNiveau = new(0.22f, 0.08f);

        [Header("Forge, pièges, mortier")]
        [Tooltip("Prix de chaque niveau d'amélioration.")]
        public int[] prixForge = { 3000, 6000, 12000 };
        [Min(0)] public int prixPiege = 1000;
        [Min(1f)] public float dureePiege = 20f;
        [Min(1f)] public float rechargePiege = 40f;
        [Tooltip("Dégâts à un joueur pris dans un piège, deux fois par seconde.")]
        [Min(0f)] public float degatsPiege = 15f;
        [Min(0)] public int prixMortier = 750;
        [Range(1, 10)] public int obusMortier = 3;
        [Min(1f)] public float rechargeMortier = 90f;
        [Tooltip("Le mortier ne tire pas plus près d'un joueur, en mètres.")]
        [Min(0f)] public float distanceMortier = 6f;

        [Header("Barricades, établi, courant")]
        [Tooltip("Planches d'une barricade entière.")]
        [Range(1, 10)] public int planches = 5;
        [Tooltip("Secondes pour clouer une planche.")]
        [Min(0.1f)] public float dureePlanche = 0.8f;
        [Min(0)] public int pointsPlanche = 10;
        [Tooltip("Planches payées à un joueur pendant un round. Les suivantes ne rapportent rien.")]
        [Min(0)] public int planchesPayees = 8;
        [Tooltip("Secondes entre deux planches arrachées à une même barricade.")]
        [Min(0.1f)] public float intervalleArrachage = 1.1f;
        [Min(0f)] public float dureeFabrication = 3f;
        [Min(0f)] public float dureeInterrupteur = 1.5f;

        [Header("Grenades et équipements")]
        [Min(0)] public int prixGrenades = 250;
        [Range(0, 10)] public int grenadesDepart = 2;
        [Range(0, 10)] public int grenadesPleines = 4;
        [Tooltip("Grenades reçues au début de chaque round.")]
        [Range(0, 10)] public int grenadesParRound = 1;
        [Tooltip("Secondes entre le lancer et l'explosion.")]
        [Min(0.5f)] public float meche = 2.6f;
        [Min(0.1f)] public float rayonGrenade = 5.5f;
        [Tooltip("Dégâts au centre, puis ajout à chaque round.")]
        public Vector2 degatsGrenade = new(350f, 60f);
        [Tooltip("Part des dégâts qu'un joueur se fait avec ses propres explosifs. Les autres joueurs n'en reçoivent jamais.")]
        [Range(0f, 1f)] public float degatsSurSoi = 0.6f;
        [Range(1, 10)] public int equipementMaximum = 3;
        [Min(1f)] public float dureeLeurre = 9f;
        [Min(1f)] public float porteeLeurre = 24f;
        [Tooltip("Secondes avant qu'une mine posée puisse exploser, puis avant qu'elle disparaisse.")]
        public Vector2 dureeMine = new(1f, 180f);
        [Min(0.1f)] public float declenchementMine = 1.3f;

        [Header("Bonus lâchés par les ennemis")]
        [Range(0f, 1f)] public float chanceBonus = 0.03f;
        [Min(0)] public int bonusParRound = 4;
        [Min(1f)] public float dureeBonusAuSol = 25f;
        [Tooltip("Distance à laquelle on les ramasse en marchant, en mètres.")]
        [Min(0.1f)] public float porteeBonus = 1.3f;
        [Min(1f)] public float dureeColere = 20f;
        [Min(1f)] public float dureeDoubleSolde = 30f;
        [Min(0)] public int pointsSalve = 300;

        [Header("Événements")]
        [Min(1)] public int premierRoundDefi = 2;
        [Range(0f, 1f)] public float chanceDefi = 0.4f;
        [Min(0)] public int pointsDefi = 500;
        [Min(1)] public int premierRoundEvenement = 4;
        [Range(0f, 1f)] public float chanceBrouillard = 0.15f;
        [Range(0f, 1f)] public float chanceBombardement = 0.15f;
        [Min(1f)] public float dureeBrouillard = 75f;
        [Tooltip("Brouillard de la map multiplié par ce nombre.")]
        [Min(1f)] public float epaisseurBrouillard = 3.5f;
        [Range(1, 40)] public int obusBombardement = 10;
        [Tooltip("Secondes entre l'annonce d'un obus et sa chute.")]
        [Min(0.5f)] public float dureeChuteObus = 2.6f;
        [Min(0.1f)] public float rayonObus = 5f;
        [Tooltip("Dégâts au centre d'un obus ennemi, pour un joueur.")]
        [Min(0f)] public float degatsObusJoueur = 80f;
        [Min(1)] public int premierRoundMarchand = 4;
        [Range(0f, 1f)] public float chanceMarchand = 0.25f;
        [Min(1f)] public float dureeMarchand = 75f;
        [Min(0)] public int prixMarchand = 1500;

        [Header("Entraide")]
        [Tooltip("Points donnés à la fois à un autre joueur.")]
        [Min(1)] public int pointsDon = 500;
        [Min(0f)] public float dureeDon = 0.8f;
        [Tooltip("Secondes avant qu'un repère disparaisse.")]
        [Min(1f)] public float dureeMarque = 8f;

        [Header("Contrôles du serveur")]
        [Tooltip("Distance maximale pour utiliser une porte ou une arme murale, en mètres.")]
        [Min(0.5f)] public float porteeObjets = 2.5f;
        [Tooltip("Écart accepté entre un tir et la position connue de l'ennemi, en mètres.")]
        [Min(0f)] public float toleranceTir = 0.6f;
        [Tooltip("Retard maximal accepté, en secondes : un joueur à 100 ms doit toucher ce qu'il voit.")]
        [Range(0.1f, 1f)] public float retardMaximal = 0.8f;

        /// <summary>Numéro d'un atout, ou -1.</summary>
        public int NumeroAtout(string id)
        {
            for (var i = 0; i < atouts.Length; i++) // lu à chaque image devant un comptoir : FindIndex allouerait
            {
                if (atouts[i].id == id)
                    return i;
            }
            return -1;
        }

        public int GrenadesMaximum(FicheJoueur fiche) => grenadesPleines + (fiche.A(Atout.Gilet) ? grenadesGilet : 0);

        /// <summary>Dégâts d'une explosion amie au centre, à ce round.</summary>
        public float DegatsExplosion(int round) => degatsGrenade.x + degatsGrenade.y * round;

        /// <summary>Ennemis vivants en même temps, pour ce nombre de joueurs.</summary>
        public int VivantsMaximum(int joueurs) =>
            Mathf.Min(vivantsPlafond, vivantsBase + vivantsParJoueur * (Mathf.Max(joueurs, 1) - 1));

        /// <summary>Ennemis à tuer pendant tout le round.</summary>
        public int Total(int round, int joueurs)
        {
            var total = (totalBase + totalParRound * round + totalCarre * round * round)
                        * (1f + totalParJoueur * (Mathf.Max(joueurs, 1) - 1));
            return Mathf.Clamp(Mathf.RoundToInt(total), 1, ushort.MaxValue);
        }

        public float VieEnnemi(int round)
        {
            var vieFixe = vieBase + vieParRound * (Mathf.Min(round, roundPalier) - 1);
            // Mathf.Pow donne l'infini aux rounds extrêmes : Min le ramène au plafond.
            return Mathf.Min(viePlafond, vieFixe * Mathf.Pow(vieFacteur, Mathf.Max(0, round - roundPalier)));
        }

        public float Intervalle(int round, int joueurs) => Mathf.Max(intervalleMinimum,
            intervalle * Mathf.Pow(intervalleFacteur, round - 1) / (1f + 0.25f * (Mathf.Max(joueurs, 1) - 1)));

        public float PartCoureurs(int round) => round < premierRoundCoureurs
            ? 0f
            : Mathf.Min(coureursMaximum, coureursParRound * (round - premierRoundCoureurs + 1));
    }
}
