using UnityEngine;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Partie;

namespace ZombieSurvivor.Jeu
{
    /// <summary>Règles changées par la ligne de commande de l'hôte, pour essayer vite ce qui est cher ou rare.</summary>
    static class ReglagesDemandes
    {
        const float k_PointsParDefaut = 20000f;

        /// <summary>Les règles du projet, ou une copie changée si l'hôte l'a demandé.</summary>
        public static ReglagesPartie Lire(ArgumentsLancement arguments, ReglagesPartie normales)
        {
            var points = arguments.Contient(ArgumentsLancement.Points);
            var evenements = arguments.Contient(ArgumentsLancement.Evenements);
            if (!points && !evenements)
                return normales;

            var regles = Object.Instantiate(normales);
            if (points)
                regles.pointsDepart = (int)Mathf.Clamp(arguments.Nombre(ArgumentsLancement.Points, k_PointsParDefaut), 0f, 1000000f);
            if (evenements)
            {
                regles.chanceBonus = 0.35f;
                regles.bonusParRound = 20;
                regles.premierRoundDefi = regles.premierRoundEvenement = regles.premierRoundMarchand = 1;
                regles.chanceDefi = regles.chanceMarchand = 1f;
                regles.chanceBrouillard = regles.chanceBombardement = 0.5f;
            }
            return regles;
        }
    }
}
