using UnityEngine;

namespace ZombieSurvivor.Joueur
{
    /// <summary>
    /// Tout ce qui assombrit ou colore la vue en VR, dessiné en une fois devant chaque œil : confort pendant les
    /// déplacements, tête dans un mur, fondu, blessures.
    /// </summary>
    [RequireComponent(typeof(MeshRenderer))]
    public sealed class VoileVr : MonoBehaviour
    {
        const int k_Coups = 4;
        const float k_DureeCoup = 0.9f;
        const float k_DureeFondu = 0.25f;

        static readonly int k_Vignette = Shader.PropertyToID("_Vignette");
        static readonly int k_Noir = Shader.PropertyToID("_Noir");
        static readonly int k_Rouge = Shader.PropertyToID("_Rouge");
        static readonly int k_CoupsRecus = Shader.PropertyToID("_Coups");

        readonly Vector4[] m_Coups = new Vector4[k_Coups];
        readonly Vector3[] m_Directions = new Vector3[k_Coups];
        MeshRenderer m_Rendu;
        MaterialPropertyBlock m_Valeurs;
        int m_Prochain;
        float m_Vignette;
        float m_Mur;
        float m_Fondu;
        float m_Rouge;

        /// <summary>Noir actuel, de 0 à 1.</summary>
        public float Noir => Mathf.Max(m_Mur, m_Fondu);
        public float Vignette => m_Vignette;

        /// <summary>La tête est dans un mur, ou derrière : on ne voit plus et on ne peut plus agir.</summary>
        public bool Aveugle => m_Mur > 0.8f;

        void Awake()
        {
            m_Rendu = GetComponent<MeshRenderer>();
            m_Rendu.localBounds = new Bounds(Vector3.zero, Vector3.one * 10000f); // le shader se place seul devant les yeux
            m_Valeurs = new MaterialPropertyBlock();
        }

        /// <summary>Noir complet, puis retour de l'image.</summary>
        public void Fondre() => m_Fondu = 1f;

        /// <summary>Marque sur le bord de la vue, du côté d'où vient le coup.</summary>
        /// <param name="direction">Direction du coup, de l'ennemi vers le joueur, dans le monde.</param>
        public void Blesser(Vector3 direction, float force)
        {
            m_Directions[m_Prochain] = -direction;
            m_Coups[m_Prochain].z = Mathf.Clamp(force, 0.4f, 1f);
            m_Prochain = (m_Prochain + 1) % k_Coups;
        }

        /// <param name="lacet">Direction de la tête, en degrés.</param>
        /// <param name="vignette">Confort, de 0 à 1.</param>
        /// <param name="mur">Noir voulu par un mur, de 0 à 1.</param>
        /// <param name="rouge">Bords rouges, de 0 à 1.</param>
        /// <param name="dt">Temps réel.</param>
        public void Montrer(float lacet, float vignette, float mur, float rouge, float dt)
        {
            m_Vignette = Mathf.MoveTowards(m_Vignette, vignette, dt * (vignette > m_Vignette ? 6f : 3f));
            m_Mur = Mathf.MoveTowards(m_Mur, mur, dt * (mur > m_Mur ? 14f : 6f));
            m_Fondu = Mathf.MoveTowards(m_Fondu, 0f, dt / k_DureeFondu);
            m_Rouge = Mathf.MoveTowards(m_Rouge, rouge, dt * 2f);

            var blesse = false;
            var tete = Quaternion.Euler(0f, -lacet, 0f);
            for (var i = 0; i < k_Coups; i++)
            {
                var force = Mathf.MoveTowards(m_Coups[i].z, 0f, dt / k_DureeCoup);
                var cote = tete * m_Directions[i]; // devant est en haut de la vue, derrière en bas
                var direction = new Vector2(cote.x, cote.z).normalized;
                m_Coups[i] = new Vector4(direction.x, direction.y, force, 0f);
                blesse |= force > 0f;
            }

            m_Rendu.enabled = blesse || m_Vignette > 0.001f || Noir > 0.001f || m_Rouge > 0.001f;
            if (!m_Rendu.enabled)
                return;
            m_Valeurs.SetFloat(k_Vignette, m_Vignette);
            m_Valeurs.SetFloat(k_Noir, Noir);
            m_Valeurs.SetFloat(k_Rouge, m_Rouge);
            m_Valeurs.SetVectorArray(k_CoupsRecus, m_Coups);
            m_Rendu.SetPropertyBlock(m_Valeurs);
        }
    }
}
