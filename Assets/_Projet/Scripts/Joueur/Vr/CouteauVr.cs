using UnityEngine;
using ZombieSurvivor.Armes;

namespace ZombieSurvivor.Joueur
{
    /// <summary>
    /// Coups de couteau par de vrais mouvements. Il faut de la vitesse, un élan dans une même direction, et avoir
    /// ramené la main entre deux coups : secouer la main ne donne rien.
    /// </summary>
    public sealed class CouteauVr
    {
        const float k_VitesseElan = 0.9f;
        const float k_MemeSens = 0.35f;

        readonly MesuresVr m_Mesures;
        Vector3 m_Pointe;
        Vector3 m_Milieu;
        Vector3 m_Sens;
        float m_Elan;
        bool m_Commence;
        bool m_Siffle;

        // Après un coup : point et sens de la frappe, pour vérifier que la main est revenue.
        bool m_Revenir;
        Vector3 m_DernierCoup;
        Vector3 m_DernierSens;

        public ModeleCouteau Modele { get; }

        public CouteauVr(ModeleCouteau modele, MesuresVr mesures)
        {
            Modele = modele;
            m_Mesures = mesures;
        }

        /// <summary>La main vient de prendre le couteau.</summary>
        public void Commencer()
        {
            m_Commence = m_Revenir = m_Siffle = false;
            m_Elan = 0f;
        }

        /// <summary>
        /// Suit la lame pendant une image. Rend vrai tant qu'elle peut blesser : le coup va de <paramref name="de"/>
        /// à la position actuelle de la pointe.
        /// </summary>
        /// <param name="origine">Repère de suivi : seuls les gestes comptent, pas les déplacements au joystick.</param>
        /// <param name="siffle">Vrai une fois par coup, quand la lame prend sa vitesse.</param>
        public bool Avancer(Transform origine, float dt, out Vector3 de, out Vector3 milieu, out bool siffle)
        {
            var pointe = origine.InverseTransformPoint(Modele.pointe.position);
            var centre = origine.InverseTransformPoint((Modele.pointe.position + Modele.baseLame.position) * 0.5f);
            de = origine.TransformPoint(m_Pointe);
            milieu = origine.TransformPoint(m_Milieu);
            siffle = false;
            var pas = pointe - m_Pointe;
            m_Pointe = pointe;
            m_Milieu = centre;
            if (!m_Commence)
            {
                m_Commence = true;
                return false;
            }
            if (dt <= 0f)
                return false;

            var longueur = pas.magnitude;
            var vitesse = longueur / dt;
            if (m_Revenir && Vector3.Dot(m_DernierCoup - pointe, m_DernierSens) > m_Mesures.reculLame)
                m_Revenir = false;

            if (vitesse < k_VitesseElan || m_Elan > 0f && Vector3.Dot(pas, m_Sens) < longueur * k_MemeSens)
            {
                m_Elan = 0f; // arrêt ou demi-tour : il faut reprendre de l'élan
                m_Siffle = false;
                return false;
            }
            m_Sens = m_Elan > 0f ? Vector3.Slerp(m_Sens, pas / longueur, 0.4f) : pas / longueur;
            m_Elan += longueur;
            if (m_Revenir || vitesse < m_Mesures.vitesseLame || m_Elan < m_Mesures.elanLame)
                return false;
            siffle = !m_Siffle;
            m_Siffle = true;
            return true;
        }

        /// <summary>Le coup a porté : la main doit revenir avant le suivant.</summary>
        public void Porter()
        {
            m_Revenir = true;
            m_DernierCoup = m_Pointe;
            m_DernierSens = m_Sens;
            m_Elan = 0f;
        }
    }
}
