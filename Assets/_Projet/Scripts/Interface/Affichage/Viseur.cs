using UnityEngine;
using UnityEngine.UIElements;
using ZombieSurvivor.Coeur;

namespace ZombieSurvivor.Interface
{
    /// <summary>
    /// Croix de visée, marqueur de touche et direction des coups reçus. Redessiné seulement quand quelque chose change.
    /// </summary>
    public sealed class Viseur : VisualElement
    {
        const float k_DureeTouche = 0.28f;
        const float k_DureeCoup = 1.3f;
        const float k_RayonCoups = 210f;
        const float k_Trait = 7f;

        struct Coup
        {
            /// <summary>Direction dans le monde, en degrés : l'arc tourne avec la vue.</summary>
            public float Lacet;
            public float Reste;
        }

        static readonly Color s_Croix = new(0.90f, 0.89f, 0.86f, 0.62f);
        static readonly Color s_Ombre = new(0f, 0f, 0f, 0.35f);
        static readonly Color s_Tete = new(0.80f, 0.20f, 0.14f);
        static readonly Color s_Coup = new(0.42f, 0.03f, 0.02f, 0.7f);

        readonly Coup[] m_Coups = new Coup[4];
        float m_Ecart;
        float m_Opacite;
        float m_Touche;
        bool m_Tete;
        float m_Lacet;

        public Viseur()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("viseur");
            generateVisualContent += Dessiner;
        }

        /// <param name="ecart">Du centre au début des traits, en pixels du panneau.</param>
        /// <param name="opacite">Zéro : pas de croix.</param>
        /// <param name="lacet">Direction du regard, en degrés.</param>
        public void Avancer(float ecart, float opacite, float lacet, float dt)
        {
            var sale = Mathf.Abs(ecart - m_Ecart) > 0.3f || Mathf.Abs(opacite - m_Opacite) > 0.01f || m_Touche > 0f;
            m_Touche = Mathf.Max(0f, m_Touche - dt);
            for (var i = 0; i < m_Coups.Length; i++)
            {
                sale |= m_Coups[i].Reste > 0f;
                m_Coups[i].Reste = Mathf.Max(0f, m_Coups[i].Reste - dt);
            }
            m_Lacet = lacet;
            if (!sale)
                return;
            m_Ecart = ecart;
            m_Opacite = opacite;
            MarkDirtyRepaint();
        }

        public void Toucher(ZoneCorps zone)
        {
            // Une balle peut traverser plusieurs corps : une tête touchée reste montrée comme telle.
            m_Tete = zone == ZoneCorps.Tete || m_Tete && m_Touche >= k_DureeTouche;
            m_Touche = k_DureeTouche;
        }

        /// <param name="direction">Direction du coup, de l'ennemi vers le joueur.</param>
        public void Blesser(Vector3 direction)
        {
            var plusAncien = 0;
            for (var i = 1; i < m_Coups.Length; i++)
            {
                if (m_Coups[i].Reste < m_Coups[plusAncien].Reste)
                    plusAncien = i;
            }
            m_Coups[plusAncien] = new Coup { Lacet = Mathf.Atan2(-direction.x, -direction.z) * Mathf.Rad2Deg, Reste = k_DureeCoup };
        }

        void Dessiner(MeshGenerationContext contexte)
        {
            var p = contexte.painter2D;
            var c = contentRect.center;
            p.lineCap = LineCap.Butt;
            if (m_Opacite > 0.01f)
            {
                Croix(p, c, s_Ombre, 3.5f);
                Croix(p, c, s_Croix, 1.6f);
            }
            if (m_Touche > 0f)
            {
                var couleur = m_Tete ? s_Tete : s_Croix;
                couleur.a = m_Touche / k_DureeTouche;
                p.strokeColor = couleur;
                p.lineWidth = m_Tete ? 5f : 3f;
                var debut = m_Tete ? 9f : 8f;
                var fin = m_Tete ? 26f : 18f;
                for (var i = 0; i < 4; i++)
                {
                    var sens = new Vector2((i & 1) == 0 ? -0.707f : 0.707f, i < 2 ? -0.707f : 0.707f);
                    Trait(p, c + sens * debut, c + sens * fin);
                }
            }
            foreach (var coup in m_Coups)
            {
                if (coup.Reste <= 0f)
                    continue;
                var couleur = s_Coup;
                couleur.a = Mathf.Clamp01(coup.Reste / k_DureeCoup * 1.6f) * 0.6f;
                var angle = coup.Lacet - m_Lacet - 90f; // zéro : à droite de l'écran
                p.strokeColor = couleur;
                p.lineWidth = 9f;
                p.BeginPath();
                p.Arc(c, k_RayonCoups, angle - 17f, angle + 17f);
                p.Stroke();
            }
        }

        void Croix(Painter2D p, Vector2 c, Color couleur, float epaisseur)
        {
            couleur.a *= m_Opacite;
            p.strokeColor = couleur;
            p.lineWidth = epaisseur;
            var bord = (epaisseur - 2.5f) * 0.5f;
            var debut = m_Ecart - bord;
            var fin = m_Ecart + k_Trait + bord;
            Trait(p, c + new Vector2(debut, 0f), c + new Vector2(fin, 0f));
            Trait(p, c - new Vector2(debut, 0f), c - new Vector2(fin, 0f));
            Trait(p, c + new Vector2(0f, debut), c + new Vector2(0f, fin));
            Trait(p, c - new Vector2(0f, debut), c - new Vector2(0f, fin));
        }

        static void Trait(Painter2D p, Vector2 a, Vector2 b)
        {
            p.BeginPath();
            p.MoveTo(a);
            p.LineTo(b);
            p.Stroke();
        }
    }
}
