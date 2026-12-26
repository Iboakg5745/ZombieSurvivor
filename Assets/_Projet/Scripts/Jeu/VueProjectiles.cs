using System;
using System.Collections.Generic;
using UnityEngine;
using ZombieSurvivor.Armes;
using ZombieSurvivor.Joueur;
using ZombieSurvivor.Partie;
using Object = UnityEngine.Object;

namespace ZombieSurvivor.Jeu
{
    /// <summary>Grenades, leurres, mines et obus : leur vol, leurs rebonds et leurs explosions.</summary>
    public sealed class VueProjectiles
    {
        const float k_VitesseObus = 60f;
        const float k_ObusVisible = 0.8f;
        const float k_DureeSifflement = 1.8f;
        const float k_ToursParSeconde = 2.2f;
        const float k_PorteeExplosion = 130f;
        const float k_PorteeSifflement = 45f;
        const float k_PorteeRebond = 15f;
        const float k_PorteeLeurre = 50f;
        const float k_EntreTirsLeurre = 0.9f;
        const float k_EntreDeuxBouffees = 0.05f;

        sealed class Vue
        {
            public Projectile Projectile;
            public Trajectoire Vol;
            public Transform Modele;

            /// <summary>Cercle au sol qui prévient d'un obus ennemi, ou null.</summary>
            public Transform Cible;
            public float Lacet;
            public int Rebonds;
            public bool Siffle;

            /// <summary>Heure de la prochaine bouffée d'une mèche, ou du prochain coup d'un leurre.</summary>
            public double ProchainEffet;
        }

        static readonly int s_Genres = Enum.GetValues(typeof(GenreProjectile)).Length;

        readonly MondePartie m_Monde;
        readonly Transform m_Racine;
        readonly AudioClip m_TirLeurre;
        readonly List<Vue> m_Vues = new();
        readonly Stack<Transform>[] m_Libres = new Stack<Transform>[s_Genres + 1];
        Vector3 m_Derniere;

        /// <summary>Une explosion vient de se produire ici.</summary>
        public event Action<Vector3> Explosion;

        public VueProjectiles(MondePartie monde, Transform racine)
        {
            m_Monde = monde;
            m_Racine = racine;
            for (var i = 0; i < m_Libres.Length; i++)
                m_Libres[i] = new Stack<Transform>();
            m_TirLeurre = Array.Find(monde.Contenu.armes.armes, a => a.famille == FamilleArme.Fusil)?.sonTir;
            foreach (var projectile in monde.Client.Projectiles)
                Lancer(projectile);
            monde.Client.ProjectileLance += Lancer;
            monde.Client.ProjectileFini += Finir;
        }

        /// <summary>Déplace tout ce qui vole. Une fois par image.</summary>
        public void Afficher(double heure)
        {
            var serveur = m_Monde.Client.HeureServeur(heure);
            foreach (var vue in m_Vues)
            {
                if (vue.Projectile.EstObus)
                    AvancerObus(vue, serveur);
                else
                    AvancerVol(vue, serveur);
            }
        }

        void AvancerObus(Vue vue, double serveur)
        {
            var reste = (float)(vue.Projectile.Fin - serveur);
            if (!vue.Siffle && reste < k_DureeSifflement)
            {
                vue.Siffle = true;
                m_Monde.Sons.Jouer(m_Monde.Contenu.sons.obusChute, vue.Projectile.Depart + Vector3.up * 2f, 0.9f, k_PorteeSifflement, 0.05f);
            }
            var visible = reste is < k_ObusVisible and > -0.2f;
            if (vue.Modele.gameObject.activeSelf != visible)
                vue.Modele.gameObject.SetActive(visible);
            vue.Modele.position = vue.Projectile.Depart + Vector3.up * (Mathf.Max(0f, reste) * k_VitesseObus);
            if (vue.Cible != null)
                vue.Cible.localScale = Vector3.one * (m_Monde.Contenu.reglages.rayonObus * (0.85f + 0.15f * Mathf.Sin((float)serveur * 9f)));
        }

        void AvancerVol(Vue vue, double serveur)
        {
            vue.Vol.Avancer(m_Monde.Map, serveur);
            vue.Modele.position = vue.Vol.Lisser(serveur);
            if (vue.Vol.Rebonds != vue.Rebonds)
            {
                vue.Rebonds = vue.Vol.Rebonds;
                if (vue.Vol.Vitesse.sqrMagnitude > 0.5f || vue.Vol.Posee)
                    m_Monde.Sons.Jouer(m_Monde.Contenu.sons.rebonds, vue.Vol.Position, 0.7f, k_PorteeRebond);
            }

            var debout = Quaternion.Euler(0f, vue.Lacet, 0f);
            if (vue.Projectile.Genre == GenreProjectile.Grenade)
            {
                if (!vue.Vol.Posee)
                    vue.Modele.rotation = debout * Quaternion.Euler((float)(serveur - vue.Projectile.Debut) * 360f * k_ToursParSeconde, 0f, 0f);
                if (serveur < vue.ProchainEffet)
                    return;
                vue.ProchainEffet = serveur + k_EntreDeuxBouffees;
                m_Monde.Effets.Fumer(vue.Modele.position + vue.Modele.up * 0.07f, 0.03f);
                return;
            }
            vue.Modele.rotation = debout;
            if (vue.Projectile.Genre != GenreProjectile.Leurre || !vue.Vol.Posee || serveur < vue.ProchainEffet)
                return;
            vue.ProchainEffet = serveur + k_EntreTirsLeurre;
            var bouche = vue.Modele.TransformPoint(0f, 0.32f, 0.5f);
            m_Monde.Effets.Souffle(bouche, vue.Modele.forward, 0.25f);
            m_Monde.Sons.Jouer(m_TirLeurre, bouche, 0.55f, k_PorteeLeurre, 0.06f);
        }

        void Lancer(Projectile projectile)
        {
            var vue = new Vue
            {
                Projectile = projectile,
                Vol = new Trajectoire(projectile),
                Modele = Prendre((int)projectile.Genre, m_Monde.Contenu.projectiles[(int)projectile.Genre]),
                Lacet = Mathf.Atan2(projectile.Elan.x, projectile.Elan.z) * Mathf.Rad2Deg
            };
            vue.Modele.SetPositionAndRotation(projectile.Depart, projectile.EstObus ? Quaternion.Euler(180f, 0f, 0f) : Quaternion.Euler(0f, vue.Lacet, 0f));
            vue.Modele.gameObject.SetActive(!projectile.EstObus);
            if (projectile.Genre == GenreProjectile.Obus)
            {
                vue.Cible = Prendre(s_Genres, m_Monde.Contenu.cibleObus);
                vue.Cible.position = projectile.Depart + Vector3.up * 0.05f;
            }
            m_Vues.Add(vue);
        }

        void Finir(Projectile projectile, Vector3? explosion)
        {
            var indice = m_Vues.FindIndex(v => v.Projectile.Numero == projectile.Numero);
            if (indice >= 0)
            {
                var vue = m_Vues[indice];
                m_Vues.RemoveAt(indice);
                m_Derniere = vue.Modele.position;
                Rendre((int)projectile.Genre, vue.Modele);
                if (vue.Cible != null)
                    Rendre(s_Genres, vue.Cible);
            }
            if (explosion is not { } centre)
            {
                if (indice >= 0 && projectile.Genre == GenreProjectile.Leurre)
                    m_Monde.Effets.Nuage(m_Derniere, 0.6f);
                return;
            }
            m_Monde.Effets.Exploser(centre, projectile.EstObus ? 1.3f : 1f);
            m_Monde.Sons.Jouer(m_Monde.Contenu.sons.explosions, centre + Vector3.up, 1f, k_PorteeExplosion);
            Explosion?.Invoke(centre);
        }

        Transform Prendre(int reserve, GameObject prefab)
        {
            var modele = m_Libres[reserve].Count > 0 ? m_Libres[reserve].Pop() : Object.Instantiate(prefab, m_Racine).transform;
            modele.gameObject.SetActive(true);
            return modele;
        }

        void Rendre(int reserve, Transform modele)
        {
            modele.gameObject.SetActive(false);
            m_Libres[reserve].Push(modele);
        }
    }
}
