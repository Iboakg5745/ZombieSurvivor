using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace ZombieSurvivor.Maps
{
    /// <summary>
    /// Lumière générale d'une map : ciel, brouillard, lumière ambiante, reflets et lune. Tout est calculé pendant
    /// l'exécution, sans rien de précalculé. <see cref="Retirer"/> remet ce qu'il y avait avant.
    /// </summary>
    sealed class AmbianceAppliquee
    {
        const int k_CoteReflet = 16;

        /// <summary>Densité prise pour base d'une nappe de brouillard sur une map qui n'en a pas.</summary>
        const float k_DensiteMinimale = 0.015f;

        static readonly int k_Ciel = Shader.PropertyToID("_Ciel");
        static readonly int k_Horizon = Shader.PropertyToID("_Horizon");
        static readonly int k_Astre = Shader.PropertyToID("_Astre");
        static readonly int k_VersAstre = Shader.PropertyToID("_VersAstre");
        static readonly int k_Couverture = Shader.PropertyToID("_Couverture");
        static readonly int k_Humidite = Shader.PropertyToID("_Humidite");

        readonly Scene m_Scene = SceneManager.GetActiveScene();
        readonly AmbientMode m_Mode = RenderSettings.ambientMode;
        readonly Color m_Haut = RenderSettings.ambientSkyColor;
        readonly Color m_Milieu = RenderSettings.ambientEquatorColor;
        readonly Color m_Bas = RenderSettings.ambientGroundColor;
        readonly bool m_Brouillard = RenderSettings.fog;
        readonly FogMode m_ModeBrouillard = RenderSettings.fogMode;
        readonly Color m_CouleurBrouillard = RenderSettings.fogColor;
        readonly float m_Densite = RenderSettings.fogDensity;
        readonly Material m_AncienCiel = RenderSettings.skybox;
        readonly Light m_AncienAstre = RenderSettings.sun;
        readonly DefaultReflectionMode m_ModeReflet = RenderSettings.defaultReflectionMode;
        readonly Texture m_AncienReflet = RenderSettings.customReflectionTexture;
        readonly float m_IntensiteReflet = RenderSettings.reflectionIntensity;

        readonly Material m_Ciel;
        readonly Cubemap m_Reflet;
        readonly Color m_CouleurCiel;
        readonly Color m_CouleurHorizon;
        readonly Color m_CouleurAstre;
        readonly float m_DensiteMap;

        /// <param name="modeleCiel">Ciel du catalogue, copié. Null : ciel uni, à la couleur du brouillard.</param>
        /// <param name="parent">Porte la lune.</param>
        public AmbianceAppliquee(AmbianceMap ambiance, Material modeleCiel, Transform parent)
        {
            var ciel = Couleur(ambiance.ciel);
            var ambiante = Couleur(ambiance.ambiante);
            var brouillard = Couleur(ambiance.brouillard);
            var astre = Couleur(ambiance.astre);
            (m_CouleurCiel, m_CouleurHorizon, m_CouleurAstre, m_DensiteMap) = (ciel, brouillard, astre, ambiance.densiteBrouillard);

            var lune = new GameObject("Lune").AddComponent<Light>();
            lune.transform.SetParent(parent, false);
            lune.transform.rotation = Quaternion.Euler(ambiance.hauteurAstre, ambiance.directionAstre, 0f);
            lune.type = LightType.Directional;
            lune.color = astre;
            lune.intensity = ambiance.intensiteAstre;
            lune.shadows = LightShadows.Soft;
            var versAstre = -lune.transform.forward;

            // Un peu plus clair vers le haut que vers le bas : sans cela, tout ce qui est à l'ombre semble plat.
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = ambiante * 1.25f;
            RenderSettings.ambientEquatorColor = ambiante;
            RenderSettings.ambientGroundColor = ambiante * 0.55f;
            RenderSettings.fog = ambiance.densiteBrouillard > 0f;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = ambiance.densiteBrouillard;
            RenderSettings.fogColor = brouillard;
            RenderSettings.sun = lune;

            if (modeleCiel != null)
            {
                m_Ciel = new Material(modeleCiel) { name = "Ciel de la map" };
                m_Ciel.SetColor(k_Ciel, ciel);
                m_Ciel.SetColor(k_Horizon, brouillard);
                m_Ciel.SetColor(k_Astre, astre);
                m_Ciel.SetVector(k_VersAstre, versAstre);
                m_Ciel.SetFloat(k_Couverture, ambiance.nuages);
            }
            Shader.SetGlobalFloat(k_Humidite, ambiance.humidite);
            RenderSettings.skybox = m_Ciel;

            m_Reflet = CreerReflet(ciel, brouillard, astre * ambiance.intensiteAstre, versAstre);
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = m_Reflet;
            RenderSettings.reflectionIntensity = 1f;
        }

        /// <summary>Nappe de brouillard : l'air s'épaissit et le ciel s'y perd.</summary>
        /// <param name="part">De 0, le temps normal de la map, à 1.</param>
        public void Embrumer(float part, float epaisseur)
        {
            var densite = Mathf.Lerp(m_DensiteMap, Mathf.Max(m_DensiteMap, k_DensiteMinimale) * epaisseur, part);
            RenderSettings.fog = densite > 0f;
            RenderSettings.fogDensity = densite;
            if (m_Ciel == null)
                return;
            m_Ciel.SetColor(k_Ciel, Color.Lerp(m_CouleurCiel, m_CouleurHorizon, part));
            m_Ciel.SetColor(k_Astre, m_CouleurAstre * (1f - 0.9f * part));
        }

        public void Retirer()
        {
            // Ces réglages appartiennent à la scène active : si elle a changé, l'ancienne est partie avec les siens.
            if (SceneManager.GetActiveScene() == m_Scene)
            {
                RenderSettings.ambientMode = m_Mode;
                RenderSettings.ambientSkyColor = m_Haut;
                RenderSettings.ambientEquatorColor = m_Milieu;
                RenderSettings.ambientGroundColor = m_Bas;
                RenderSettings.fog = m_Brouillard;
                RenderSettings.fogMode = m_ModeBrouillard;
                RenderSettings.fogColor = m_CouleurBrouillard;
                RenderSettings.fogDensity = m_Densite;
                RenderSettings.skybox = m_AncienCiel;
                RenderSettings.sun = m_AncienAstre;
                RenderSettings.defaultReflectionMode = m_ModeReflet;
                RenderSettings.customReflectionTexture = m_AncienReflet;
                RenderSettings.reflectionIntensity = m_IntensiteReflet;
            }
            Shader.SetGlobalFloat(k_Humidite, 0f);
            Object.Destroy(m_Ciel);
            Object.Destroy(m_Reflet);
        }

        /// <summary>Lit une couleur « #RRVVBB », et rien d'autre.</summary>
        public static bool LireCouleur(string texte, out Color couleur)
        {
            couleur = Color.black;
            return texte is { Length: 7 } && texte[0] == '#' && ColorUtility.TryParseHtmlString(texte, out couleur);
        }

        public static Color Couleur(string texte) => LireCouleur(texte, out var couleur) ? couleur : Color.black;

        /// <summary>
        /// Petit reflet du ciel et de la lune. Sans lui, les armes en métal seraient noires, ou refléteraient
        /// le ciel d'une autre scène.
        /// </summary>
        static Cubemap CreerReflet(Color ciel, Color horizon, Color astre, Vector3 versAstre)
        {
            var reflet = new Cubemap(k_CoteReflet, TextureFormat.RGBAHalf, true) { name = "Reflet de la map" };
            var pixels = new Color[k_CoteReflet * k_CoteReflet];
            for (var face = CubemapFace.PositiveX; face <= CubemapFace.NegativeZ; face++)
            {
                for (var i = 0; i < pixels.Length; i++)
                {
                    var direction = Direction(face, (i % k_CoteReflet + 0.5f) / k_CoteReflet * 2f - 1f,
                        (i / k_CoteReflet + 0.5f) / k_CoteReflet * 2f - 1f);
                    var halo = Mathf.Pow(Mathf.Clamp01(Vector3.Dot(direction, versAstre)), 12f);
                    pixels[i] = Color.Lerp(horizon, ciel, direction.y * 1.5f).linear * (direction.y < 0f ? 1f + direction.y * 0.7f : 1f)
                                + astre.linear * halo;
                }
                reflet.SetPixels(pixels, face);
            }
            reflet.Apply(true, true);
            return reflet;
        }

        static Vector3 Direction(CubemapFace face, float u, float v) => (face switch
        {
            CubemapFace.PositiveX => new Vector3(1f, -v, -u),
            CubemapFace.NegativeX => new Vector3(-1f, -v, u),
            CubemapFace.PositiveY => new Vector3(u, 1f, v),
            CubemapFace.NegativeY => new Vector3(u, -1f, -v),
            CubemapFace.PositiveZ => new Vector3(u, -v, 1f),
            _ => new Vector3(-u, -v, -1f)
        }).normalized;
    }
}
