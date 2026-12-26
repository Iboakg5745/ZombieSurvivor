using UnityEngine;

namespace ZombieSurvivor.Maps
{
    /// <summary>Forme d'une tyrolienne, la même pour le fil dessiné et pour le joueur qui s'y suspend.</summary>
    public static class Cable
    {
        /// <summary>Hauteur des deux poulies au-dessus du pied de leur mât.</summary>
        const float k_HauteurDepart = 6.3f;
        const float k_HauteurArrivee = 5.3f;

        /// <summary>Creux au milieu, pour un mètre de câble.</summary>
        const float k_Creux = 0.025f;

        /// <summary>Du fil aux pieds du joueur, bras levés.</summary>
        const float k_Suspendu = 1.95f;

        /// <summary>Parts du trajet où il s'accroche, puis se laisse retomber.</summary>
        const float k_Accroche = 0.12f;
        const float k_Descente = 0.1f;

        /// <summary>Point du fil entre les poulies.</summary>
        /// <param name="depart">Pied du mât de départ.</param>
        /// <param name="arrivee">Pied du mât d'arrivée.</param>
        /// <param name="part">De 0 au départ à 1 à l'arrivée.</param>
        public static Vector3 Fil(Vector3 depart, Vector3 arrivee, float part)
        {
            var creux = Vector3.Distance(depart, arrivee) * k_Creux * 4f * part * (1f - part);
            return Vector3.Lerp(depart, arrivee, part) + Vector3.up * (Mathf.Lerp(k_HauteurDepart, k_HauteurArrivee, part) - creux);
        }

        /// <summary>Pieds du joueur pendant la descente : il monte au fil, le suit, puis revient au sol.</summary>
        public static Vector3 Pieds(Vector3 depart, Vector3 arrivee, float part)
        {
            var accroche = Mathf.SmoothStep(0f, 1f, Mathf.Min(part / k_Accroche, (1f - part) / k_Descente));
            return Vector3.Lerp(Vector3.Lerp(depart, arrivee, part), Fil(depart, arrivee, part) + Vector3.down * k_Suspendu, accroche);
        }
    }
}
