using UnityEngine;
using ZombieSurvivor.Coeur;

namespace ZombieSurvivor.Joueur
{
    /// <summary>Grenade ou équipement visible dans une main ou à la ceinture. Les modèles sont créés la première fois.</summary>
    public sealed class ExplosifTenu
    {
        readonly GameObject[] m_Prefabs;
        readonly GameObject[] m_Modeles;
        readonly Transform m_Racine;

        public ExplosifTenu(MondePartie monde, Transform racine)
        {
            m_Prefabs = monde.Contenu.projectiles;
            m_Modeles = new GameObject[m_Prefabs.Length];
            m_Racine = racine;
        }

        /// <param name="objet">Ce qui est tenu. Tout ce qui n'est pas un explosif cache les modèles.</param>
        public void Montrer(ObjetTenu objet, Vector3 position, Quaternion rotation)
        {
            var genre = objet.Projectile();
            for (var i = 0; i < m_Modeles.Length; i++)
            {
                if (i == genre && m_Modeles[i] == null)
                    m_Modeles[i] = Object.Instantiate(m_Prefabs[i], m_Racine);
                if (m_Modeles[i] != null && m_Modeles[i].activeSelf != (i == genre))
                    m_Modeles[i].SetActive(i == genre);
            }
            if (genre >= 0 && genre < m_Modeles.Length)
                m_Modeles[genre].transform.SetPositionAndRotation(position, rotation);
        }

        public void Cacher() => Montrer(ObjetTenu.Rien, default, Quaternion.identity);
    }
}
