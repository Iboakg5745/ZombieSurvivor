using UnityEngine;
using ZombieSurvivor.Coeur;

namespace ZombieSurvivor.Joueur
{
    /// <summary>Le dernier chargeur éjecté : il tombe, reste au sol un moment, puis disparaît.</summary>
    public sealed class ChargeurTombe
    {
        const float k_Duree = 6f;

        readonly Transform m_Racine;
        Transform m_Modele;
        GameObject m_Chargeur;
        Vector3 m_Vitesse;
        float m_Reste;
        bool m_AuSol;

        public ChargeurTombe(Transform racine) => m_Racine = racine;

        /// <param name="modele">Chargeur en place dans l'arme : il en est la copie.</param>
        public void Lacher(Transform modele, Vector3 vitesse)
        {
            if (m_Modele != modele)
            {
                if (m_Chargeur != null)
                    Object.Destroy(m_Chargeur);
                m_Modele = modele;
                m_Chargeur = Object.Instantiate(modele.gameObject, m_Racine);
                m_Chargeur.transform.localScale = modele.lossyScale;
            }
            m_Chargeur.transform.SetPositionAndRotation(modele.position, modele.rotation);
            m_Chargeur.SetActive(true);
            m_Vitesse = vitesse;
            m_Reste = k_Duree;
            m_AuSol = false;
        }

        public void Avancer(float dt)
        {
            if (m_Reste <= 0f || dt <= 0f)
                return;
            m_Reste -= dt;
            if (m_Reste <= 0f)
            {
                m_Chargeur.SetActive(false);
                return;
            }
            if (m_AuSol)
                return;

            m_Vitesse += Physics.gravity * dt;
            var chute = m_Chargeur.transform;
            var pas = m_Vitesse * dt;
            if (Physics.Raycast(chute.position, pas, out var sol, pas.magnitude + 0.02f, Couches.MasqueMap, QueryTriggerInteraction.Ignore))
            {
                m_AuSol = true;
                chute.SetPositionAndRotation(sol.point + sol.normal * 0.015f, Quaternion.LookRotation(sol.normal, chute.forward));
                return;
            }
            chute.position += pas;
            chute.Rotate(160f * dt, 40f * dt, 0f, Space.Self);
        }
    }
}
