using UnityEngine;

namespace ZombieSurvivor.Joueur
{
    /// <summary>Petites fonctions partagées par les calculs du corps d'un joueur.</summary>
    static class MembreHumain
    {
        /// <summary>Part d'un lissage exponentiel, indépendante du nombre d'images par seconde.</summary>
        public static float Suivre(float rapidite, float dt) => 1f - Mathf.Exp(-rapidite * dt);

        public static float Doux(float debut, float fin, float x)
        {
            var t = Mathf.Clamp01((x - debut) / (fin - debut));
            return t * t * (3f - 2f * t);
        }

        /// <summary>Remplace une valeur absurde (NaN, infini) reçue du réseau ou d'un casque mal suivi.</summary>
        public static Vector3 Valide(Vector3 v, Vector3 secours, float limite) =>
            v.sqrMagnitude < limite * limite ? v : secours;

        public static Quaternion Valide(Quaternion q)
        {
            var carre = q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w;
            if (!(carre > 1e-4f && carre < 1e4f))
                return Quaternion.identity;
            var k = 1f / Mathf.Sqrt(carre);
            return new Quaternion(q.x * k, q.y * k, q.z * k, q.w * k);
        }

        /// <summary>Part d'une rotation autour d'un axe, en degrés entre -180 et 180.</summary>
        public static float Torsion(in Quaternion q, in Vector3 axe)
        {
            var angle = 2f * Mathf.Atan2(q.x * axe.x + q.y * axe.y + q.z * axe.z, q.w) * Mathf.Rad2Deg;
            return angle > 180f ? angle - 360f : angle < -180f ? angle + 360f : angle;
        }
    }
}
