using UnityEngine;
using ZombieSurvivor.Coeur;

namespace ZombieSurvivor.Joueur
{
    /// <summary>Un pas tous les quelques décimètres parcourus au sol.</summary>
    public sealed class BruitsDePas
    {
        const float k_Pas = 1.5f;
        const float k_PasCourse = 2.1f;
        const float k_Portee = 14f;

        readonly LecteurSons m_Lecteur;
        readonly CatalogueSons m_Sons;
        Vector3 m_Derniere;
        float m_Parcouru;

        public BruitsDePas(LecteurSons lecteur, CatalogueSons sons)
        {
            m_Lecteur = lecteur;
            m_Sons = sons;
        }

        public void Avancer(Vector3 pieds, Posture posture, float volume)
        {
            var ecart = pieds - m_Derniere;
            ecart.y = 0f;
            m_Derniere = pieds;
            // Un grand saut est une téléportation. En l'air ou accroupi, on n'entend rien.
            if (ecart.sqrMagnitude > 1f || (posture & (Posture.EnLAir | Posture.Accroupi)) != 0)
                return;

            m_Parcouru += ecart.magnitude;
            if (m_Parcouru < ((posture & Posture.Course) != 0 ? k_PasCourse : k_Pas))
                return;
            m_Parcouru = 0f;
            m_Lecteur.Jouer(m_Sons.pas, pieds, volume, k_Portee, 0.1f);
        }
    }
}
