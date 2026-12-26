using System;
using UnityEngine;
using ZombieSurvivor.Coeur;

namespace ZombieSurvivor.Ennemis
{
    /// <summary>
    /// Capsule attachée à un os, que les balles et les lames peuvent toucher. Les tirs sont rares et les zombies
    /// nombreux : ce calcul au moment du tir coûte bien moins que des centaines de colliders déplacés à chaque image.
    /// </summary>
    [Serializable]
    public struct VolumeTouche
    {
        public Transform os;

        [Tooltip("Extrémités de la capsule, dans le repère de l'os.")]
        public Vector3 debut;
        public Vector3 fin;

        [Tooltip("Rayon en mètres, dans le monde.")]
        public float rayon;
        public ZoneCorps zone;

        /// <summary>Distance le long du rayon où la capsule est touchée, ou faux.</summary>
        /// <param name="marge">Ajoutée au rayon de la capsule, en mètres : épaisseur d'une lame, geste imprécis.</param>
        public bool Toucher(Vector3 origine, Vector3 direction, float portee, float marge, out float distance)
        {
            var a = os.TransformPoint(debut);
            var b = os.TransformPoint(fin);
            return RayonCapsule(origine, direction, portee, a, b, rayon + marge, out distance);
        }

        /// <summary>Rayon contre capsule. <paramref name="direction"/> est normalisée.</summary>
        public static bool RayonCapsule(Vector3 origine, Vector3 direction, float portee, Vector3 a, Vector3 b,
            float rayon, out float distance)
        {
            distance = 0f;
            var ab = b - a;
            var ao = origine - a;
            var longueur2 = ab.sqrMagnitude;
            var rayon2 = rayon * rayon;

            // Départ déjà dans la capsule : bouche du canon collée au zombie, lame plantée.
            var pres = longueur2 < 1e-8f ? 0f : Mathf.Clamp01(Vector3.Dot(ao, ab) / longueur2);
            if ((ao - ab * pres).sqrMagnitude <= rayon2)
                return true;

            var meilleure = float.PositiveInfinity;
            if (longueur2 >= 1e-8f)
            {
                // Cylindre infini autour de l'axe, puis contrôle que le point est entre les deux extrémités.
                var abd = Vector3.Dot(ab, direction);
                var abo = Vector3.Dot(ab, ao);
                var qa = longueur2 - abd * abd;
                if (qa > 1e-8f)
                {
                    var qb = longueur2 * Vector3.Dot(ao, direction) - abo * abd;
                    var qc = longueur2 * ao.sqrMagnitude - abo * abo - rayon2 * longueur2;
                    var h = qb * qb - qa * qc;
                    if (h < 0f)
                        return false; // passe à côté du cylindre, donc aussi des deux sphères
                    var t = (-qb - Mathf.Sqrt(h)) / qa;
                    var y = abo + t * abd;
                    if (t >= 0f && y >= 0f && y <= longueur2)
                        meilleure = t;
                }
                RayonSphere(origine - b, direction, rayon2, ref meilleure);
            }
            RayonSphere(ao, direction, rayon2, ref meilleure);

            distance = meilleure;
            return meilleure <= portee;
        }

        static void RayonSphere(Vector3 co, Vector3 direction, float rayon2, ref float meilleure)
        {
            var b = Vector3.Dot(co, direction);
            var h = b * b - (co.sqrMagnitude - rayon2);
            if (h < 0f)
                return;
            var t = -b - Mathf.Sqrt(h);
            if (t >= 0f && t < meilleure)
                meilleure = t;
        }
    }
}
