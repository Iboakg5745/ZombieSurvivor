using UnityEngine;
using ZombieSurvivor.Coeur;

namespace ZombieSurvivor.Joueur
{
    /// <summary>
    /// Lampe électrique de tranchée, pendue à la vareuse. Elle suit le regard avec un peu de retard et vacille parfois.
    /// Tous les joueurs voient celles des autres ; seule la sienne porte des ombres et un rebond.
    /// </summary>
    public sealed class LampeTorse : MonoBehaviour
    {
        const float k_Portee = 26f;
        const float k_Force = 58f;

        /// <summary>La sienne est reculée derrière le torse : un zombie tout proche n'est pas blanc, et ses bras ne la bouchent pas.</summary>
        const float k_Recul = 0.6f;
        const float k_ForceRebond = 1.5f;
        const int k_CoteFaisceau = 128;

        static readonly int k_LampeSoi = Shader.PropertyToID("_LampeSoi");
        static readonly Color s_Couleur = new(1f, 0.83f, 0.60f);

        Light m_Lampe;
        Light m_Rebond;
        Texture2D m_Faisceau;
        int m_CoucheMap;
        float m_ProchainRate;
        float m_FinRate;
        bool m_Connue;
        float m_Recul;

        public bool Allumee => m_Lampe != null && m_Lampe.enabled;

        public void Preparer(bool soi)
        {
            m_CoucheMap = LayerMask.GetMask("Map");
            m_Faisceau = CreerFaisceau();
            m_Lampe = gameObject.AddComponent<Light>();
            m_Lampe.type = LightType.Spot;
            m_Lampe.range = k_Portee;
            m_Lampe.spotAngle = 76f;
            m_Lampe.innerSpotAngle = 70f; // le bord vient de la forme du faisceau
            m_Lampe.color = s_Couleur;
            m_Lampe.cookie = m_Faisceau;
            m_Lampe.shadows = soi ? LightShadows.Soft : LightShadows.None;
            m_Lampe.shadowNearPlane = soi ? k_Recul + 0.15f : 0.25f;
            m_Recul = soi ? k_Recul : 0f;
            m_Lampe.shadowStrength = 0.96f;
            m_Lampe.enabled = false;
            if (!soi)
                return;
            m_Rebond = new GameObject("Rebond de la lampe").AddComponent<Light>();
            m_Rebond.transform.SetParent(transform.parent, false);
            m_Rebond.type = LightType.Point;
            m_Rebond.range = 6.5f;
            m_Rebond.color = s_Couleur * new Color(0.95f, 0.86f, 0.74f);
            m_Rebond.shadows = LightShadows.None;
            m_Rebond.enabled = false;
        }

        void OnDestroy() => Destroy(m_Faisceau);

        void OnDisable()
        {
            m_Connue = false;
            if (m_Rebond != null)
                Shader.SetGlobalFloat(k_LampeSoi, 0f);
        }

        public void Montrer(in PoseJoueur pose, float dt)
        {
            var allumee = pose.A(Posture.Lampe);
            m_Lampe.enabled = allumee;
            if (m_Rebond != null)
            {
                m_Rebond.enabled = allumee;
                Shader.SetGlobalFloat(k_LampeSoi, allumee ? 1f : 0f);
            }
            if (!allumee)
                return;

            var corps = Quaternion.Euler(0f, pose.Lacet, 0f);
            var cote = pose.A(Posture.Gaucher) ? 0.17f : -0.17f;
            var voulue = pose.RotationTete * Quaternion.Euler(2f, 0f, 0f);
            transform.rotation = m_Connue ? Quaternion.Slerp(transform.rotation, voulue, 1f - Mathf.Exp(-15f * dt)) : voulue;
            m_Connue = true;
            transform.position = pose.Pieds + pose.Tete + corps * new Vector3(cote, -0.23f, 0.16f) - transform.forward * m_Recul;

            var force = Vaciller(Time.time);
            m_Lampe.intensity = k_Force * force;
            if (m_Rebond == null)
                return;

            // La tache de lumière éclaire à son tour ce qui l'entoure.
            var avant = transform.forward;
            var touche = Physics.Raycast(transform.position, avant, out var mur, 13f, m_CoucheMap);
            m_Rebond.intensity = touche ? k_ForceRebond * force : 0f;
            if (touche)
                m_Rebond.transform.position = Vector3.Lerp(m_Rebond.transform.position, mur.point + mur.normal * 0.7f, 1f - Mathf.Exp(-14f * dt));
        }

        /// <summary>Une vieille pile : la lumière tremble à peine, avec un raté de temps en temps.</summary>
        float Vaciller(float heure)
        {
            if (heure > m_ProchainRate)
            {
                m_FinRate = m_ProchainRate > 0f ? heure + Random.Range(0.10f, 0.45f) : 0f;
                m_ProchainRate = heure + Random.Range(11f, 34f);
            }
            var tremblement = 0.96f + 0.04f * Mathf.PerlinNoise(heure * 9f, 3f);
            return heure < m_FinRate ? tremblement * Mathf.Lerp(0.05f, 0.75f, Mathf.PerlinNoise(heure * 34f, 8f)) : tremblement;
        }

        /// <summary>Forme du faisceau : un centre chaud, des anneaux de réflecteur bosselé et un verre sale.</summary>
        static Texture2D CreerFaisceau()
        {
            var texture = new Texture2D(k_CoteFaisceau, k_CoteFaisceau, TextureFormat.RGBA32, true, true)
            {
                name = "Faisceau de la lampe", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[k_CoteFaisceau * k_CoteFaisceau];
            for (var i = 0; i < pixels.Length; i++)
            {
                var p = new Vector2(i % k_CoteFaisceau + 0.5f, i / k_CoteFaisceau + 0.5f) / k_CoteFaisceau * 2f - Vector2.one;
                p += new Vector2(Mathf.PerlinNoise(p.x * 2f + 5f, p.y * 2f) - 0.5f, Mathf.PerlinNoise(p.x * 2f, p.y * 2f + 9f) - 0.5f) * 0.10f;
                var rayon = p.magnitude;
                var lumiere = Mathf.Exp(-rayon * rayon * 11f) + 0.30f * Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.52f, 0.92f, rayon));
                lumiere *= 1f + 0.10f * Mathf.Sin(rayon * 34f) * Mathf.InverseLerp(0.1f, 0.5f, rayon);
                lumiere *= 0.80f + 0.32f * Mathf.PerlinNoise(p.x * 5f + 20f, p.y * 5f + 3f);
                var o = (byte)Mathf.RoundToInt(Mathf.Clamp01(lumiere * 0.85f) * 255f);
                pixels[i] = new Color32(o, o, o, o);
            }
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }
    }
}
