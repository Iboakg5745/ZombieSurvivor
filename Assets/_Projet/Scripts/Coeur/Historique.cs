using System;

namespace ZombieSurvivor.Coeur
{
    /// <summary>
    /// Derniers états datés d'un objet. Sert à dessiner entre deux messages, et au serveur à revoir
    /// ce qu'un joueur voyait au moment de son tir.
    /// </summary>
    public sealed class Historique<T> where T : struct
    {
        readonly double[] m_Heures;
        readonly T[] m_Etats;
        readonly Func<T, T, float, T> m_Melanger;
        int m_Dernier = -1;
        int m_Nombre;

        public Historique(int capacite, Func<T, T, float, T> melanger)
        {
            m_Heures = new double[capacite];
            m_Etats = new T[capacite];
            m_Melanger = melanger;
        }

        public bool Vide => m_Nombre == 0;

        public double DerniereHeure => m_Heures[m_Dernier];

        public void Effacer()
        {
            m_Nombre = 0;
            m_Dernier = -1;
        }

        /// <summary>Ajoute un état. Un message arrivé en retard, plus vieux que le dernier, est ignoré.</summary>
        public bool Ajouter(double heure, in T etat)
        {
            if (m_Nombre > 0 && heure <= m_Heures[m_Dernier])
                return false;

            m_Dernier = (m_Dernier + 1) % m_Heures.Length;
            m_Heures[m_Dernier] = heure;
            m_Etats[m_Dernier] = etat;
            m_Nombre = Math.Min(m_Nombre + 1, m_Heures.Length);
            return true;
        }

        /// <summary>État à une heure donnée. Avant le premier ou après le dernier, renvoie l'état connu le plus proche.</summary>
        public bool Lire(double heure, out T etat)
        {
            etat = default;
            if (m_Nombre == 0)
                return false;

            var suivant = m_Dernier;
            if (heure >= m_Heures[suivant])
            {
                etat = m_Etats[suivant];
                return true;
            }

            for (var i = 1; i < m_Nombre; i++)
            {
                var precedent = (m_Dernier - i + m_Heures.Length) % m_Heures.Length;
                if (m_Heures[precedent] <= heure)
                {
                    var part = (heure - m_Heures[precedent]) / (m_Heures[suivant] - m_Heures[precedent]);
                    etat = m_Melanger(m_Etats[precedent], m_Etats[suivant], (float)part);
                    return true;
                }
                suivant = precedent;
            }
            etat = m_Etats[suivant];
            return true;
        }
    }
}
