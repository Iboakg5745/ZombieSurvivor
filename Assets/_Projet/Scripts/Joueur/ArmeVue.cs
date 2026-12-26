using UnityEngine;
using ZombieSurvivor.Armes;

namespace ZombieSurvivor.Joueur
{
    /// <summary>Une arme dessinée dans la main d'un joueur : le modèle et ses pièces mobiles, accordés à son état.</summary>
    public sealed class ArmeVue
    {
        const float k_DureeRecul = 0.1f;
        const float k_VitesseCulasse = 9f;

        float m_Recul = 1f;
        float m_Ouverture;
        GameObject m_MunitionsEnMain;

        public DonneesArme Donnees { get; }
        public ModeleArme Modele { get; }

        public ArmeVue(DonneesArme donnees, Transform parent)
        {
            Donnees = donnees;
            Modele = Object.Instantiate(donnees.prefab, parent);
            Modele.gameObject.SetActive(false);
        }

        public void Montrer(bool visible)
        {
            if (Modele.gameObject.activeSelf != visible)
                Modele.gameObject.SetActive(visible);
            if (!visible)
                RangerMunitions();
        }

        public void Placer(Vector3 position, Quaternion rotation) => Modele.transform.SetPositionAndRotation(position, rotation);

        /// <summary>La glissière d'un pistolet recule toute seule. Un verrou attend la main du joueur.</summary>
        public void Tirer()
        {
            if (Donnees.mecanisme == Mecanisme.ChargeurAmovible)
                m_Recul = 0f;
        }

        /// <summary>Amène les pièces mobiles vers l'état de l'arme.</summary>
        public void Suivre(in EtatArme etat, float dt)
        {
            m_Recul = Mathf.Min(1f, m_Recul + dt / k_DureeRecul);
            m_Ouverture = Mathf.MoveTowards(m_Ouverture, etat.CulasseOuverte ? 1f : 0f, k_VitesseCulasse * dt);
            Modele.PlacerCulasse(Mathf.Max(m_Ouverture, Mathf.Sin(m_Recul * Mathf.PI)));
            // Sur un fusil à verrou, ce repère est la lame-chargeur : elle n'est là que pendant le geste.
            Modele.MontrerChargeur(etat.ChargeurEnPlace && Donnees.mecanisme == Mecanisme.ChargeurAmovible);
            Modele.MontrerCartouches(etat);
        }

        /// <summary>Une main tient la culasse : elle suit cette ouverture, de 0 à 1.</summary>
        public void TenirCulasse(float ouverture)
        {
            m_Ouverture = ouverture;
            m_Recul = 1f;
            Modele.PlacerCulasse(ouverture);
        }

        /// <summary>Chargeur ou lame-chargeur dans une main, copié du modèle. À rappeler à chaque image du geste.</summary>
        public void MontrerMunitions(Vector3 position, Quaternion rotation)
        {
            if (Modele.chargeur == null)
                return;
            if (m_MunitionsEnMain == null)
            {
                m_MunitionsEnMain = Object.Instantiate(Modele.chargeur.gameObject, Modele.transform.parent);
                m_MunitionsEnMain.transform.localScale = Modele.chargeur.lossyScale;
            }
            m_MunitionsEnMain.SetActive(true);
            m_MunitionsEnMain.transform.SetPositionAndRotation(position, rotation);
        }

        public void RangerMunitions()
        {
            if (m_MunitionsEnMain != null)
                m_MunitionsEnMain.SetActive(false);
        }
    }
}
