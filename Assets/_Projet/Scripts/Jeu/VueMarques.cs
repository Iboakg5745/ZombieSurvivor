using System.Collections.Generic;
using UnityEngine;
using ZombieSurvivor.Joueur;
using ZombieSurvivor.Partie;

namespace ZombieSurvivor.Jeu
{
    /// <summary>
    /// Repères posés par les joueurs : une flèche pour un lieu, un point d'exclamation pour un danger, un losange pour un
    /// objet. Ils se voient à travers les murs et gardent la même taille à l'œil de près comme de loin.
    /// </summary>
    public sealed class VueMarques
    {
        const float k_Hauteur = 0.35f;
        const float k_DegresParSeconde = 60f;
        const float k_TailleParMetre = 0.07f;

        /// <summary>Un seul repère par joueur : le nouveau remplace l'ancien.</summary>
        sealed class Vue
        {
            public byte Joueur;
            public GameObject[] Modeles;
            public GameObject Montre;
            public Vector3 Place;
            public double Fin;
        }

        readonly MondePartie m_Monde;
        readonly Transform m_Racine;
        readonly List<Vue> m_Vues = new();

        public VueMarques(MondePartie monde, Transform racine)
        {
            m_Monde = monde;
            m_Racine = racine;
            monde.Client.MarquePosee += Poser;
        }

        public void Afficher(double heure, Vector3 camera, float dt)
        {
            foreach (var vue in m_Vues)
            {
                if (vue.Montre == null)
                    continue;
                if (heure >= vue.Fin)
                {
                    vue.Montre.SetActive(false);
                    vue.Montre = null;
                    continue;
                }
                var place = vue.Montre.transform;
                var taille = Mathf.Clamp(Vector3.Distance(camera, vue.Place) * k_TailleParMetre, 0.35f, 3f);
                place.localScale = Vector3.one * taille;
                place.position = vue.Place + Vector3.up * (k_Hauteur + 0.12f * taille * Mathf.Sin((float)heure * 4f));
                place.Rotate(0f, k_DegresParSeconde * dt, 0f);
            }
        }

        void Poser(Marque marque)
        {
            var genre = (int)marque.Genre;
            var modeles = m_Monde.Contenu.marques;
            var vue = m_Vues.Find(v => v.Joueur == marque.Joueur);
            if (vue == null)
                m_Vues.Add(vue = new Vue { Joueur = marque.Joueur, Modeles = new GameObject[modeles.Length] });
            if (vue.Montre != null)
                vue.Montre.SetActive(false);
            if (vue.Modeles[genre] == null)
                vue.Modeles[genre] = Object.Instantiate(modeles[genre], m_Racine);
            vue.Montre = vue.Modeles[genre];
            vue.Montre.SetActive(true);
            vue.Place = marque.Position;
            vue.Fin = Time.timeAsDouble + m_Monde.Contenu.reglages.dureeMarque;
            m_Monde.Sons.JouerInterface(m_Monde.Contenu.sons.repere, m_Monde.Options.volumeInterface);
        }
    }
}
