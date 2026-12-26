using System.Collections.Generic;
using UnityEngine;
using ZombieSurvivor.Joueur;
using ZombieSurvivor.Partie;

namespace ZombieSurvivor.Jeu
{
    /// <summary>
    /// Ce qui est par terre : une arme jetée vole de la main jusqu'au sol et y reste couchée, un bonus tourne sur place.
    /// Tout clignote avant de disparaître.
    /// </summary>
    public sealed class VueSol
    {
        const float k_VitesseVol = 6f;
        const float k_HauteurVol = 0.35f;
        const float k_ToursEnVol = 540f;
        const float k_PorteeSon = 20f;
        const float k_HauteurBonus = 0.36f;
        const float k_DegresParSeconde = 70f;

        /// <summary>Une chose posée depuis plus longtemps est déjà par terre quand on la découvre.</summary>
        const double k_VolRecent = 1d;

        sealed class Vue
        {
            public ChoseAuSol Chose;

            /// <summary>L'un ou l'autre.</summary>
            public ArmeVue Arme;
            public GameObject Bonus;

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
        readonly Stack<GameObject>[] m_BonusLibres;

        /// <param name="racine">Reçoit les modèles. La détruire suffit à tout enlever.</param>
        public VueSol(MondePartie monde, Transform racine)
        {
            m_Monde = monde;
            m_Racine = racine;
            m_Libres = new Stack<ArmeVue>[monde.Contenu.armes.armes.Length];
            for (var i = 0; i < m_Libres.Length; i++)
                m_Libres[i] = new Stack<ArmeVue>();
            m_BonusLibres = new Stack<GameObject>[monde.Contenu.bonus.Length];
            for (var i = 0; i < m_BonusLibres.Length; i++)
                m_BonusLibres[i] = new Stack<GameObject>();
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
                var visible = Visible((float)(vue.Chose.Fin - serveur));
                if (vue.Bonus != null)
                {
                    if (vue.Bonus.activeSelf != visible)
                        vue.Bonus.SetActive(visible);
                    vue.Bonus.transform.Rotate(0f, k_DegresParSeconde * dt, 0f);
                    continue;
                }
                if (vue.Vol < 1f)
                {
                    vue.Vol = Mathf.Min(1f, vue.Vol + dt / vue.Duree);
                    if (vue.Vol >= 1f)
                        m_Monde.Sons.Jouer(m_Monde.Contenu.sons.impactsDecor, vue.Place, 0.6f, k_PorteeSon);
                }
                Placer(vue);
                vue.Arme.Montrer(visible);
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
            if (chose.Genre == GenreAuSol.Bonus)
                PoserBonus(chose);
            else if (!chose.Arme.EstVide)
                PoserArme(chose);
        }

        void PoserBonus(ChoseAuSol chose)
        {
            var libres = m_BonusLibres[chose.Valeur];
            var bonus = libres.Count > 0 ? libres.Pop() : Object.Instantiate(m_Monde.Contenu.bonus[chose.Valeur], m_Racine);
            bonus.transform.position = chose.Position + Vector3.up * k_HauteurBonus;
            bonus.SetActive(true);
            m_Monde.Effets.Nuage(bonus.transform.position, 0.5f);
            m_Vues.Add(new Vue { Chose = chose, Bonus = bonus });
        }

        void PoserArme(ChoseAuSol chose)
        {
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
            var vue = m_Vues[indice];
            m_Vues.RemoveAt(indice);
            if (vue.Bonus != null)
            {
                vue.Bonus.SetActive(false);
                m_BonusLibres[chose.Valeur].Push(vue.Bonus);
                return;
            }
            vue.Arme.Montrer(false);
            m_Libres[chose.Arme.Arme].Push(vue.Arme);
        }
    }
}
