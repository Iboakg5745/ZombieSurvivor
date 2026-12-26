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

        [Header("Contrôles du serveur")]
        [Tooltip("Distance maximale pour utiliser une porte ou une arme murale, en mètres.")]
        [Min(0.5f)] public float porteeObjets = 2.5f;
        [Tooltip("Écart accepté entre un tir et la position connue de l'ennemi, en mètres.")]
        [Min(0f)] public float toleranceTir = 0.6f;
        [Tooltip("Retard maximal accepté, en secondes : un joueur à 100 ms doit toucher ce qu'il voit.")]
        [Range(0.1f, 1f)] public float retardMaximal = 0.8f;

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
