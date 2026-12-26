using UnityEngine;

namespace ZombieSurvivor.Joueur
{
    /// <summary>
    /// Buste du joueur déduit de sa seule tête : il se tourne avec retard, pour qu'un coup d'œil n'emporte pas les étuis.
    /// </summary>
    public sealed class ReperesVr
    {
        const float k_EcartMaximal = 50f;

        /// <summary>Du milieu des yeux à la base du cou.</summary>
        static readonly Vector3 k_Cou = new(0f, -0.09f, -0.09f);

        Vector3 m_Yeux;
        float m_Sol;

        /// <summary>Direction du buste, en degrés.</summary>
        public float Lacet { get; private set; }
        public Quaternion Rotation => Quaternion.Euler(0f, Lacet, 0f);

        /// <summary>Axe du corps, à la hauteur des yeux : les pieds sont dessous.</summary>
        public static Vector3 Axe(in Pose tete)
        {
            var cou = tete.position + tete.rotation * k_Cou;
            cou.y = tete.position.y;
            return cou;
        }

        /// <param name="tete">Tête dans le monde.</param>
        /// <param name="avance">Vrai pendant un déplacement : le buste s'aligne plus vite.</param>
        public void Avancer(in Pose tete, Vector3 pieds, bool avance, float dt)
        {
            m_Yeux = Axe(tete);
            m_Sol = pieds.y;
            var voulu = PosesVr.Lacet(tete.rotation);
            var ecart = Mathf.DeltaAngle(Lacet, voulu);
            Lacet += ecart * (1f - Mathf.Exp(-(avance ? 5f : 1.2f) * dt));
            ecart = Mathf.DeltaAngle(Lacet, voulu);
            Lacet += ecart - Mathf.Clamp(ecart, -k_EcartMaximal, k_EcartMaximal);
        }

        /// <summary>Rotation au joystick ou placement : le buste tourne d'un bloc avec la tête.</summary>
        public void Tourner(float degres) => Lacet += degres;

        public void Orienter(float lacet) => Lacet = lacet;

        /// <summary>Point du corps, dans le monde. X vers la droite, Y depuis les yeux, Z vers l'avant.</summary>
        public Vector3 Point(Vector3 local)
        {
            var point = m_Yeux + Rotation * local;
            point.y = Mathf.Max(point.y, m_Sol + 0.3f); // à genoux, la ceinture ne passe pas sous le sol
            return point;
        }
    }
}
