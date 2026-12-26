using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using ZombieSurvivor.Coeur;

namespace ZombieSurvivor.Rendu
{
    /// <summary>
    /// Donne son image au jeu : qualité choisie, étalonnage, brume et exposition automatique. Tout change pendant la
    /// partie, sans rien recharger. Travaille sur des copies : les fichiers du projet ne bougent jamais.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public sealed class RegieImage : MonoBehaviour
    {
        const string k_DetailsFins = "_DETAILS_FINS";

        /// <summary>Lumière moyenne visée, en puissances de deux. Basse : la nuit doit rester la nuit.</summary>
        const float k_LumiereVisee = -4.7f;
        const float k_GainMinimal = -1.4f;
        const float k_GainMaximal = 1.5f;

        /// <summary>Entre le brouillard simple, qui s'épaissit d'un coup, et la vraie brume, à visibilité égale.</summary>
        const float k_VersBrume = 1.1f;

        /// <summary>Le ciel est voilé comme un objet à cette distance.</summary>
        const float k_CielVoile = 16f;
        const float k_PeriodeDefinition = 1.5f;
        const float k_PasDefinition = 0.06f;

        static readonly int k_ForceRebonds = Shader.PropertyToID("_ForceRebonds");
        static readonly int k_Brume = Shader.PropertyToID("_Brume");
        static readonly int k_Derive = Shader.PropertyToID("_Derive");
        static readonly int k_Cote = Shader.PropertyToID("_Cote");

        [SerializeField] Camera m_Camera;
        [SerializeField] VolumeProfile m_Profil;
        [SerializeField] ComputeShader m_CalculBrume;

        UniversalAdditionalCameraData m_DonneesCamera;
        RenderPipelineAsset m_PipelinePrecedent;
        UniversalRenderPipelineAsset m_Pipeline;
        CameraCorps m_CameraCorps;
        VolumeProfile m_Copie;
        ColorAdjustments m_Couleurs;
        ReglageCameraCorps m_Objectif;
        ScreenSpaceAmbientOcclusionVolumeOverride m_Occlusion;
        ScreenSpaceReflectionVolumeSettings m_Reflets;
        MotionBlur m_Flou;
        Bloom m_Eblouissement;
        FogVolumeComponent m_Brouillard;
        RenderTexture m_Nuages;
        ReglagesGraphiques m_Reglages;
        Light m_Astre;
        bool m_Vr;
        float m_Gain;
        float m_VitesseGain;
        float m_Definition = 1f;
        float m_MoyenneImage;
        float m_ProchaineDefinition;
        Quaternion m_RotationPrecedente;
        Vector2 m_Glissement;

        /// <summary>Qualité appliquée en ce moment.</summary>
        public ReglagesGraphiques Reglages => m_Reglages;

        /// <summary>Exposition ajoutée par la caméra, en puissances de deux.</summary>
        public float Gain => m_Gain;

        /// <summary>De 0 à 1 : bords rouges et sombres d'un joueur blessé, sur écran plat.</summary>
        public float Blessure { get; set; }

        /// <summary>Hauteur du sol sous laquelle la brume s'accumule.</summary>
        public float SolBrume { get; set; }

        /// <summary>La brume est éclairée par les lumières de la map.</summary>
        public bool BrumeEclairee => m_Brouillard != null && m_Brouillard.volumetricFogEnabled.value;

        void Awake() => Preparer();

        /// <summary>Copie tout ce qui va changer pendant le jeu. Sans effet la deuxième fois.</summary>
        void Preparer()
        {
            if (m_Copie != null)
                return;
            m_DonneesCamera = m_Camera.GetUniversalAdditionalCameraData();
            m_PipelinePrecedent = QualitySettings.renderPipeline;
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset actuel)
            {
                m_Pipeline = Instantiate(actuel);
                m_Pipeline.name = "Rendu du joueur";
                QualitySettings.renderPipeline = m_Pipeline;
                foreach (var donnees in m_Pipeline.rendererDataList)
                {
                    if (donnees != null && donnees.TryGetRendererFeature(out CameraCorps fonction))
                        m_CameraCorps = fonction;
                }
            }

            m_Copie = Instantiate(m_Profil);
            for (var i = 0; i < m_Copie.components.Count; i++)
                m_Copie.components[i] = Instantiate(m_Copie.components[i]);
            m_Copie.TryGet(out m_Couleurs);
            m_Copie.TryGet(out m_Objectif);
            m_Copie.TryGet(out m_Occlusion);
            m_Copie.TryGet(out m_Reflets);
            m_Copie.TryGet(out m_Flou);
            m_Copie.TryGet(out m_Eblouissement);
            m_Copie.TryGet(out m_Brouillard);
            var volume = gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.sharedProfile = m_Copie;
            PreparerNuages();
        }

        void OnDestroy()
        {
            QualitySettings.renderPipeline = m_PipelinePrecedent;
            QualitySettings.globalTextureMipmapLimit = 0;
            Application.targetFrameRate = -1;
            Shader.DisableKeyword(k_DetailsFins);
            if (m_Copie != null)
            {
                foreach (var composant in m_Copie.components)
                    Destroy(composant);
            }
            Destroy(m_Copie);
            Destroy(m_Pipeline);
            if (m_Nuages != null)
                m_Nuages.Release();
            Destroy(m_Nuages);
        }

        /// <summary>Applique une qualité. À rappeler après chaque changement dans les options.</summary>
        public void Appliquer(ReglagesGraphiques reglages, bool vr)
        {
            Preparer(); // le jeu peut l'appeler avant le réveil de cet objet
            if (m_Reglages == null || m_Vr != vr)
            {
                m_Gain = m_VitesseGain = 0f;
                m_Couleurs.postExposure.Override(0f);
            }
            m_Reglages = reglages;
            m_Vr = vr;
            m_Definition = 1f;
            var ombres = Mathf.RoundToInt(reglages.ombres);
            var contours = Mathf.RoundToInt(reglages.contours);
            if (m_Pipeline != null)
            {
                m_Pipeline.renderScale = reglages.echelleRendu;
                m_Pipeline.msaaSampleCount = vr ? contours switch { 0 => 1, 1 => 2, _ => 4 } : 1;
                m_Pipeline.upscalingFilter = vr ? UpscalingFilterSelection.Auto
                    : contours >= 2 && reglages.echelleRendu < 0.99f ? UpscalingFilterSelection.STP
                    : reglages.echelleRendu < 0.99f ? UpscalingFilterSelection.FSR
                    : UpscalingFilterSelection.Auto;
                m_Pipeline.shadowDistance = ombres switch { 0 => 22f, 1 => 32f, 2 => 45f, _ => 60f };
                m_Pipeline.shadowCascadeCount = ombres switch { 0 => 1, 1 => 2, 2 => 3, _ => 4 };
                m_Pipeline.mainLightShadowmapResolution = ombres switch { 0 => 1024, 3 => 4096, _ => 2048 };
                m_Pipeline.additionalLightsShadowmapResolution = ombres switch { 0 => 512, 1 => 1024, 2 => 2048, _ => 4096 };
                m_Pipeline.maxAdditionalLightsCount = 8;
            }
            m_DonneesCamera.renderPostProcessing = true;
            m_DonneesCamera.antialiasing = vr || contours == 0 ? AntialiasingMode.None
                : contours == 1 ? AntialiasingMode.FastApproximateAntialiasing : AntialiasingMode.TemporalAntiAliasing;
            m_DonneesCamera.dithering = true;

            QualitySettings.globalTextureMipmapLimit = 2 - Mathf.RoundToInt(reglages.textures);
            QualitySettings.anisotropicFiltering = reglages.textures >= 1f ? AnisotropicFiltering.ForceEnable : AnisotropicFiltering.Enable;
            QualitySettings.lodBias = Mathf.Lerp(0.6f, 2f, Mathf.InverseLerp(0.4f, 1f, reglages.distance));
            QualitySettings.vSyncCount = !vr && reglages.synchroVerticale ? 1 : 0;
            Application.targetFrameRate = vr || reglages.imagesMaximum < 20f ? -1 : Mathf.RoundToInt(reglages.imagesMaximum);
            if (reglages.detailsFins)
                Shader.EnableKeyword(k_DetailsFins);
            else
                Shader.DisableKeyword(k_DetailsFins);

            var occlusion = Mathf.RoundToInt(reglages.occlusion);
            m_Occlusion.Regler(occlusion);
            var reflets = Mathf.RoundToInt(reglages.reflets);
            m_Reflets.mode.Override(!vr && reflets > 0 ? ScreenSpaceReflectionVolumeSettings.ReflectionMode.OpaquesOnly
                : ScreenSpaceReflectionVolumeSettings.ReflectionMode.Disabled);
            m_Reflets.resolution.Override(reflets >= 2 ? ScreenSpaceReflectionVolumeSettings.Resolution.Full
                : ScreenSpaceReflectionVolumeSettings.Resolution.Half);
            Shader.SetGlobalFloat(k_ForceRebonds, reglages.rebonds ? 1f : 0f);
            m_Flou.intensity.Override(vr ? 0f : reglages.flouMouvement * 0.7f);
            m_Eblouissement.highQualityFiltering.Override(ombres >= 2 && !vr);
            m_Objectif.force.Override(vr ? 0f : reglages.cameraCorps);

            var brume = vr ? 0 : Mathf.RoundToInt(reglages.brouillard);
            m_Brouillard.volumetricFogEnabled.Override(brume > 0);
            m_Brouillard.screenResolutionPercentage.Override(brume >= 2 ? 20f : 12.5f);
            m_Brouillard.volumeSliceCount.Override(brume >= 2 ? 112 : 64);
            m_Brouillard.denoisingMode.Override(brume >= 2 ? VolumetricFogDenoisingMode.Both : VolumetricFogDenoisingMode.Reprojection);
            if (m_CameraCorps != null)
                m_CameraCorps.Mesurer = !vr;
            m_Astre = null;
        }

        void LateUpdate()
        {
            if (m_Reglages == null)
                return;
            var dt = Time.unscaledDeltaTime;
            Exposer(Time.deltaTime);
            Embrumer();
            Glisser(dt);
            Adapter(dt);
            m_Objectif.blessure.Override(m_Vr ? 0f : Blessure);
            if (m_Astre != RenderSettings.sun)
                AdoucirOmbres();
        }

        /// <summary>
        /// La caméra règle seule sa lumière, avec un léger retard : elle s'ouvre lentement dans le noir et se ferme vite
        /// devant une flamme. En VR, l'exposition ne bouge pas : l'œil fait déjà ce travail.
        /// </summary>
        void Exposer(float dt)
        {
            if (m_Vr || m_CameraCorps == null || m_CameraCorps.Mesures == 0 || dt <= 0f)
                return;
            var force = Mathf.Lerp(0.45f, 1f, m_Reglages.cameraCorps);
            var voulu = Mathf.Clamp(k_LumiereVisee - m_CameraCorps.Lumiere, k_GainMinimal, k_GainMaximal) * force;
            var duree = voulu < m_Gain ? 0.16f : 0.75f;
            m_Gain = Mathf.SmoothDamp(m_Gain, voulu, ref m_VitesseGain, duree, 20f, dt);
            m_Couleurs.postExposure.Override(m_Gain);
            m_Objectif.grain.Override(Mathf.Lerp(0.035f, 0.10f, Mathf.InverseLerp(-0.5f, k_GainMaximal, m_Gain)));
        }

        /// <summary>
        /// Les maps règlent le brouillard ordinaire d'Unity. Ici, il devient une vraie brume, éclairée par les lampes et
        /// posée au ras du sol, sans changer la distance à laquelle on voit.
        /// </summary>
        void Embrumer()
        {
            var densite = RenderSettings.fogDensity * k_VersBrume;
            var eclairee = m_Brouillard.volumetricFogEnabled.value && densite > 0f;
            RenderSettings.fog = !eclairee && densite > 0f;
            m_Brouillard.active = eclairee;
            if (!eclairee)
                return;

            var couleur = RenderSettings.fogColor;
            m_Brouillard.volumetricFogDensity.Override(densite * 1.7f);
            m_Brouillard.volumetricFogBaseHeight.Override(SolBrume);
            m_Brouillard.volumetricFogMaximumHeight.Override(SolBrume + 9f);
            m_Brouillard.analyticFogEnabled.Override(true);
            m_Brouillard.analyticFogDensity.Override(Mathf.Min(1f, densite));
            m_Brouillard.analyticFogColor.Override(couleur);
            m_Brouillard.maxFogDistance.Override(k_CielVoile); // le ciel se devine derrière la brume
            if (m_Nuages == null)
                return;
            var t = Time.time;
            m_CalculBrume.SetVector(k_Derive, new Vector4(t * 0.021f, t * 0.006f, t * 0.013f, t * 0.05f));
            m_CalculBrume.Dispatch(0, m_Nuages.width / 4, m_Nuages.height / 4, m_Nuages.volumeDepth / 4);
        }

        void PreparerNuages()
        {
            if (m_CalculBrume == null || !SystemInfo.supportsComputeShaders)
                return;
            const int cote = 48;
            m_Nuages = new RenderTexture(cote, cote, 0, RenderTextureFormat.RHalf)
            {
                name = "Bancs de brume", dimension = TextureDimension.Tex3D, volumeDepth = cote, enableRandomWrite = true,
                wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear
            };
            m_Nuages.Create();
            m_CalculBrume.SetTexture(0, k_Brume, m_Nuages);
            m_CalculBrume.SetInt(k_Cote, cote);
            m_Brouillard.volumetricFogDensityMode.Override(VolumetricFogDensityMode.Texture);
            m_Brouillard.volumetricFogDensityTexture.Override(m_Nuages);
        }

        /// <summary>Un capteur lit l'image ligne par ligne : quand la caméra tourne vite, le bas de l'image prend du retard.</summary>
        void Glisser(float dt)
        {
            var rotation = m_Camera.transform.rotation;
            var ecart = Quaternion.Inverse(m_RotationPrecedente) * rotation;
            m_RotationPrecedente = rotation;
            var lacet = Mathf.DeltaAngle(0f, ecart.eulerAngles.y);
            var tangage = Mathf.DeltaAngle(0f, ecart.eulerAngles.x);
            var vitesse = dt > 0f && Mathf.Abs(lacet) < 40f ? new Vector2(lacet, -tangage) / dt : Vector2.zero;
            var voulu = Vector2.ClampMagnitude(vitesse * 0.000075f, 0.022f);
            m_Glissement = Vector2.Lerp(m_Glissement, voulu, 1f - Mathf.Exp(-22f * dt));
            m_Objectif.glissement.Override(m_Glissement);
        }

        /// <summary>Baisse la définition par petits pas quand les images prennent trop de temps, et la remonte ensuite.</summary>
        void Adapter(float dt)
        {
            if (m_Pipeline == null || !m_Reglages.definitionAdaptative || m_Vr)
                return;
            m_MoyenneImage = m_MoyenneImage <= 0f ? dt : Mathf.Lerp(m_MoyenneImage, Mathf.Min(dt, 0.1f), 0.04f);
            if (Time.unscaledTime < m_ProchaineDefinition)
                return;
            m_ProchaineDefinition = Time.unscaledTime + k_PeriodeDefinition;
            var voulue = m_Definition;
            if (m_MoyenneImage > 1f / 52f)
                voulue -= k_PasDefinition;
            else if (m_MoyenneImage < 1f / 58f)
                voulue += k_PasDefinition;
            voulue = Mathf.Clamp(voulue, 0.7f, 1f);
            if (Mathf.Approximately(voulue, m_Definition))
                return;
            m_Definition = voulue;
            m_Pipeline.renderScale = Mathf.Max(0.5f, m_Reglages.echelleRendu * m_Definition);
        }

        /// <summary>Ombres douces de l'astre, plus ou moins fines selon la qualité.</summary>
        void AdoucirOmbres()
        {
            m_Astre = RenderSettings.sun;
            if (m_Astre == null)
                return;
            var donnees = m_Astre.GetUniversalAdditionalLightData();
            donnees.softShadowQuality = Mathf.RoundToInt(m_Reglages.ombres) switch
            {
                0 => SoftShadowQuality.Low,
                1 => SoftShadowQuality.Medium,
                _ => SoftShadowQuality.High
            };
        }
    }
}
