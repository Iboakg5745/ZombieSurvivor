using UnityEngine;

namespace ZombieSurvivor.Ennemis
{
    /// <summary>Secousse amortie : reçoit une impulsion, puis revient à zéro avec un léger rebond.</summary>
    struct Ressort
    {
        const float k_Raideur = 190f;
        const float k_Frein = 17f;

        public Vector3 valeur;
        Vector3 m_Vitesse;

        public void Pousser(in Vector3 impulsion) => m_Vitesse += impulsion;

        public void Avancer(float dt)
        {
            if (valeur.sqrMagnitude + m_Vitesse.sqrMagnitude < 1e-5f)
            {
                valeur = m_Vitesse = Vector3.zero;
                return;
            }
            // Des pas courts : le ressort reste stable même après une image très longue.
            for (var reste = Mathf.Min(dt, 0.25f); reste > 0f; reste -= 1f / 90f)
            {
                var pas = Mathf.Min(reste, 1f / 90f);
                m_Vitesse += (valeur * -k_Raideur - m_Vitesse * k_Frein) * pas;
                valeur += m_Vitesse * pas;
            }
        }
    }
}
