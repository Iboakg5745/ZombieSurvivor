using System.Collections.Generic;
using UnityEngine;
using ZombieSurvivor.Joueur;
using ZombieSurvivor.Maps;
using ZombieSurvivor.Partie;

namespace ZombieSurvivor.Jeu
{
    /// <summary>
    /// Ce qu'une machine présente au-dessus d'elle : une arme, un atout en flacon ou un équipement. Chaque modèle est créé
    /// la première fois, puis gardé.
    /// </summary>
    sealed class Presentoir
    {
        const int k_Atouts = 1000;
        const int k_Projectiles = 2000;
        const float k_MilieuFlacon = 0.14f;

        /// <summary>Un atout doit se reconnaître de loin, dans la nuit.</summary>
        const float k_EclatFlacon = 1.8f;

        readonly MondePartie m_Monde;
        readonly Dictionary<int, GameObject> m_Modeles = new();
        GameObject m_Montre;

        /// <summary>À déplacer et à tourner : ce qui est présenté suit.</summary>
        public Transform Racine { get; }

        public Presentoir(MondePartie monde, Transform ancre)
        {
            m_Monde = monde;
            Racine = new GameObject("Présentoir").transform;
            Racine.SetParent(ancre, false);
        }

        /// <summary>L'arme est couchée le long de la machine.</summary>
        public void Arme(int numero)
        {
            if (!Montrer(numero))
                Garder(numero, ArmesMurales.Exposer(m_Monde.Contenu.armes[numero], Racine, Quaternion.Euler(0f, 90f, 0f)));
        }

        public void Atout(int numero, bool allume)
        {
            var cle = k_Atouts + numero;
            if (!Montrer(cle))
            {
                var flacon = Object.Instantiate(m_Monde.Contenu.flacon, Racine);
                flacon.transform.localPosition = Vector3.down * k_MilieuFlacon;
                flacon.Teinter(m_Monde.Contenu.reglages.atouts[numero].couleur * k_EclatFlacon);
                Garder(cle, flacon.gameObject);
            }
            m_Montre.GetComponent<ObjetAnime>().Allumer(allume);
        }

        public void Equipement(GenreEquipement genre)
        {
            if (genre == GenreEquipement.Aucun)
                Rien();
            else
                Projectile(genre == GenreEquipement.Leurre ? GenreProjectile.Leurre : GenreProjectile.Mine);
        }

        public void Projectile(GenreProjectile genre)
        {
            var cle = k_Projectiles + (int)genre;
            if (Montrer(cle))
                return;
            var modele = Object.Instantiate(m_Monde.Contenu.projectiles[(int)genre], Racine);
            modele.transform.localPosition = -modele.GetComponentInChildren<MeshFilter>().sharedMesh.bounds.center;
            Garder(cle, modele);
        }

        public void Rien()
        {
            if (m_Montre != null)
                m_Montre.SetActive(false);
            m_Montre = null;
        }

        /// <summary>Faux si ce modèle n'a pas encore été créé.</summary>
        bool Montrer(int cle)
        {
            if (!m_Modeles.TryGetValue(cle, out var modele))
                return false;
            if (m_Montre == modele)
                return true;
            Rien();
            modele.SetActive(true);
            m_Montre = modele;
            return true;
        }

        void Garder(int cle, GameObject modele)
        {
            Rien();
            m_Modeles[cle] = modele;
            m_Montre = modele;
        }
    }
}
