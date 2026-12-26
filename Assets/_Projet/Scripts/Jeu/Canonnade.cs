using UnityEngine;
using ZombieSurvivor.Coeur;
using ZombieSurvivor.Joueur;

namespace ZombieSurvivor.Jeu
{
    /// <summary>
    /// Artillerie à l'autre bout de la presqu'île : une lueur à l'horizon, qui éclaire les nuages et le sol, puis le
    /// grondement, en retard, venu du même côté. Rien ici ne touche au jeu : chaque joueur voit ses propres salves.
    /// </summary>
    public sealed class Canonnade
    {
        const float k_VitesseSon = 340f;

        static readonly int k_Eclair = Shader.PropertyToID("_Eclair");

        readonly MondePartie m_Monde;
        readonly AudioSource m_Source;
        readonly AudioClip[] m_Sons;
        float m_Prochaine = 6f;
        float m_Age = 100f;
        float m_Force;
        float m_Retard = -1f;
        int m_Coups;
        Vector3 m_Direction = Vector3.forward;

        /// <summary>Lueur visible en ce moment, de 0 à 1.</summary>
        public float Lueur { get; private set; }

        public Canonnade(MondePartie monde, Transform racine)
        {
            m_Monde = monde;
            m_Sons = monde.Contenu.sons.canons;
            m_Source = new GameObject("Canons au loin").AddComponent<AudioSource>();
            m_Source.transform.SetParent(racine, false);
            m_Source.spatialBlend = 1f;
            m_Source.minDistance = 100f; // à volume constant : seule la direction compte
            m_Source.dopplerLevel = 0f;
        }

        public void Avancer(Vector3 oreille, float dt)
        {
            m_Prochaine -= dt;
            m_Age += dt;
            if (m_Prochaine <= 0f)
                Tirer();

            // Deux ou trois départs très rapprochés, chacun s'éteint en un quart de seconde.
            var lueur = 0f;
            for (var i = 0; i < m_Coups; i++)
            {
                var t = m_Age - i * 0.19f;
                if (t > 0f)
                    lueur = Mathf.Max(lueur, Mathf.Exp(-t * 7f) * Mathf.Min(1f, t * 45f) * (1f - 0.2f * i));
            }
            Lueur = lueur * m_Force;
            Shader.SetGlobalVector(k_Eclair, new Vector4(m_Direction.x, m_Direction.y, m_Direction.z, Lueur));

            if (m_Retard < 0f || (m_Retard -= dt) >= 0f)
                return;
            m_Retard = -1f;
            if (m_Sons.Length == 0)
                return;
            m_Source.transform.position = oreille + m_Direction * 40f;
            m_Source.pitch = Random.Range(0.86f, 1.08f);
            m_Source.PlayOneShot(m_Sons[Random.Range(0, m_Sons.Length)], m_Monde.Options.volumeAmbiance * Mathf.Lerp(0.45f, 1f, m_Force));
        }

        void Tirer()
        {
            m_Prochaine = Random.value < 0.35f ? Random.Range(1.5f, 4f) : Random.Range(9f, 32f);
            m_Age = 0f;
            m_Coups = Random.Range(1, 4);
            m_Force = Random.Range(0.35f, 1f);
            var angle = Random.Range(0f, Mathf.PI * 2f);
            m_Direction = new Vector3(Mathf.Cos(angle), 0.06f, Mathf.Sin(angle)).normalized;
            m_Retard = Random.Range(500f, 1500f) / k_VitesseSon;
        }

        public void Arreter() => Shader.SetGlobalVector(k_Eclair, Vector4.zero);
    }
}
