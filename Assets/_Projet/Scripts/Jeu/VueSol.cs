using System.Collections.Generic;
using UnityEngine;
using ZombieSurvivor.Joueur;
using ZombieSurvivor.Partie;

namespace ZombieSurvivor.Jeu
{
    /// <summary>
    /// Armes jetées, telles qu'on les voit : elles volent de la main jusqu'à terre, y restent couchées, puis clignotent
    /// avant de disparaître.
    /// </summary>
    public sealed class VueSol
    {
        const float k_VitesseVol = 6f;
        const float k_HauteurVol = 0.35f;
        const float k_ToursEnVol = 540f;
        const float k_PorteeSon = 20f;

        /// <summary>Une chose posée depuis plus longtemps est déjà par terre quand on la découvre.</summary>
        const double k_VolRecent = 1d;

        sealed class Vue
        {
            public ChoseAuSol Chose;
            public ArmeVue Arme;

            /// <summary>Milieu du modèle dans son propre repère, puis sa place et sa rotation une fois à terre.</summary>
            public Vector3 Centre;
            public Vector3 Place;
            public Quaternion Rotation;
            public float Duree;
            public float Vol;
        }

        readonly MondePartie m_Monde;
        readonly Transform m_Racine;
        readonly List<Vue> m_Vues = new();
        readonly Stack<ArmeVue>[] m_Libres;

        /// <param name="racine">Reçoit les modèles. La détruire suffit à tout enlever.</param>
        public VueSol(MondePartie monde, Transform racine)
        {
            m_Monde = monde;
            m_Racine = racine;
            m_Libres = new Stack<ArmeVue>[monde.Contenu.armes.armes.Length];
            for (var i = 0; i < m_Libres.Length; i++)
                m_Libres[i] = new Stack<ArmeVue>();
            foreach (var chose in monde.Client.AuSol)
                Poser(chose);
            monde.Client.ChosePosee += Poser;
            monde.Client.ChoseRetiree += Retirer;
        }

        /// <summary>Anime ce qui vole ou va disparaître. Une fois par image.</summary>
        public void Afficher(double heure, float dt)
        {
            var serveur = m_Monde.Client.HeureServeur(heure);
            foreach (var vue in m_Vues)
            {
                if (vue.Vol < 1f)
                {
                    vue.Vol = Mathf.Min(1f, vue.Vol + dt / vue.Duree);
                    if (vue.Vol >= 1f)
                        m_Monde.Sons.Jouer(m_Monde.Contenu.sons.impactsDecor, vue.Place, 0.6f, k_PorteeSon);
                }
                Placer(vue);
                vue.Arme.Montrer(Visible((float)(vue.Chose.Fin - serveur)));
            }
        }

        /// <summary>Clignote de plus en plus vite pendant les dernières secondes.</summary>
        bool Visible(float reste)
        {
            var alerte = m_Monde.Contenu.reglages.alerteAuSol;
            if (reste >= alerte)
                return true;
            var passe = alerte - reste;
            return Mathf.Repeat(passe * (1.5f + passe * 0.3f), 1f) < 0.65f;
        }

        static void Placer(Vue vue)
        {
            var part = Mathf.SmoothStep(0f, 1f, vue.Vol);
            var position = Vector3.Lerp(vue.Chose.Depart, vue.Place, vue.Vol) + Vector3.up * (k_HauteurVol * 4f * vue.Vol * (1f - vue.Vol));
            var rotation = vue.Rotation * Quaternion.Euler(0f, 0f, (1f - part) * k_ToursEnVol);
            vue.Arme.Placer(position - rotation * vue.Centre, rotation);
        }

        void Poser(ChoseAuSol chose)
        {
            if (chose.Genre != GenreAuSol.Arme || chose.Arme.EstVide)
                return;
            var arme = m_Libres[chose.Arme.Arme].Count > 0
                ? m_Libres[chose.Arme.Arme].Pop()
                : new ArmeVue(m_Monde.Contenu.armes[chose.Arme.Arme], m_Racine);
            arme.Suivre(chose.Arme, 1f);
            var bornes = arme.Modele.Bornes();
            if (!m_Monde.Map.Obstacle(chose.Position + Vector3.up * 0.5f, chose.Position + Vector3.down * 0.5f, out _, out var normale))
                normale = Vector3.up;
            var recent = m_Monde.Client.HeureServeur(Time.timeAsDouble) - chose.Debut < k_VolRecent;
            var vue = new Vue
            {
                Chose = chose,
                Arme = arme,
                Centre = bornes.center,
                Place = chose.Position + normale * bornes.extents.x,
                Rotation = Quaternion.FromToRotation(Vector3.up, normale) * Quaternion.Euler(0f, chose.Lacet, 90f), // couchée sur le côté
                Duree = Mathf.Clamp(Vector3.Distance(chose.Depart, chose.Position) / k_VitesseVol, 0.15f, 0.8f),
                Vol = recent ? 0f : 1f
            };
            Placer(vue);
            m_Vues.Add(vue);
        }

        void Retirer(ChoseAuSol chose, byte joueur)
        {
            var indice = m_Vues.FindIndex(v => v.Chose.Numero == chose.Numero);
            if (indice < 0)
                return;
            m_Vues[indice].Arme.Montrer(false);
            m_Libres[chose.Arme.Arme].Push(m_Vues[indice].Arme);
            m_Vues.RemoveAt(indice);
        }
    }
}
