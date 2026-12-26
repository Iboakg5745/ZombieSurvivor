using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using ZombieSurvivor.Rendu;

namespace ZombieSurvivor.Editeur
{
    /// <summary>
    /// Prépare le rendu : fonctions du moteur (brume, reflets, caméra-corps) et étalonnage de
    /// l'image. Le jeu choisit ensuite lesquelles tournent, selon la qualité demandée par le joueur.
    /// </summary>
    public static class GenerateurRendu
    {
        public const string CheminProfil = "Assets/_Projet/Donnees/Image.asset";
        const string k_Moteur = "Assets/Settings/PC_Renderer.asset";
        const string k_Pipeline = "Assets/Settings/PC_RPAsset.asset";
        const string k_Dossier = "Assets/_Projet/Materiaux/Shaders";
        const string k_Brume = "VOLUMETRIC_FOG";

        /// <summary>Unity 6.7 livre la brume volumétrique, mais ne la compile qu'avec ce symbole.</summary>
        public static bool BrumeCompilee => PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Standalone).Contains(k_Brume);

        public static void CompilerBrume()
        {
            var symboles = PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Standalone);
            if (!BrumeCompilee)
                PlayerSettings.SetScriptingDefineSymbols(NamedBuildTarget.Standalone, symboles.Length == 0 ? k_Brume : $"{symboles};{k_Brume}");
        }

        /// <summary>Toutes les fonctions du rendu sont installées et réglées.</summary>
        public static bool EstPret()
        {
            var moteur = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(k_Moteur);
            return moteur != null && AssetDatabase.LoadAssetAtPath<VolumeProfile>(CheminProfil) != null
                && moteur.TryGetRendererFeature<VolumetricFogRendererFeature>(out _)
                && moteur.TryGetRendererFeature<ScreenSpaceReflectionRendererFeature>(out _)
                && moteur.TryGetRendererFeature<CameraCorps>(out _);
        }

        [MenuItem("Tools/Projet/Préparer le rendu", priority = 1)]
        public static void Preparer()
        {
            var moteur = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(k_Moteur);
            Installer<VolumetricFogRendererFeature>(moteur, "Brume");
            Installer<ScreenSpaceReflectionRendererFeature>(moteur, "Reflets");
            var cameraCorps = new SerializedObject(Installer<CameraCorps>(moteur, "Caméra-corps"));
            cameraCorps.FindProperty("m_Shader").objectReferenceValue = Charger<Shader>($"{k_Dossier}/CameraCorps.shader");
            cameraCorps.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(moteur);
            ReglerPipeline();
            Etalonner();
            AssetDatabase.SaveAssets();
            Debug.Log("Rendu préparé.");
        }

        static T Installer<T>(UniversalRendererData moteur, string nom) where T : ScriptableRendererFeature
        {
            if (moteur.TryGetRendererFeature<T>(out var presente))
                return presente;
            var fonction = ScriptableObject.CreateInstance<T>();
            fonction.name = nom;
            AssetDatabase.AddObjectToAsset(fonction, moteur);
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(fonction, out _, out long numero);
            var donnees = new SerializedObject(moteur);
            Ajouter(donnees.FindProperty("m_RendererFeatures")).objectReferenceValue = fonction;
            Ajouter(donnees.FindProperty("m_RendererFeatureMap")).longValue = numero;
            donnees.ApplyModifiedPropertiesWithoutUndo();
            return fonction;
        }

        static SerializedProperty Ajouter(SerializedProperty liste)
        {
            liste.arraySize++;
            return liste.GetArrayElementAtIndex(liste.arraySize - 1);
        }

        static void ReglerPipeline()
        {
            var pipeline = new SerializedObject(AssetDatabase.LoadMainAssetAtPath(k_Pipeline));
            var champs = new Dictionary<string, object>
            {
                ["m_RequireDepthTexture"] = true, ["m_RequireOpaqueTexture"] = false, ["m_SupportsHDR"] = true,
                ["m_SoftShadowsSupported"] = true, ["m_SoftShadowQuality"] = 2, ["m_AdditionalLightShadowsSupported"] = true,
                ["m_AdditionalLightsShadowmapResolution"] = 2048, ["m_AdditionalLightsPerObjectLimit"] = 8,
                ["m_SupportsLightCookies"] = true, ["m_ShadowDistance"] = 45f, ["m_ShadowDepthBias"] = 0.8f, ["m_ShadowNormalBias"] = 0.7f,
                ["m_ColorGradingMode"] = 1, ["m_ReflectionProbeBlending"] = false
            };
            foreach (var (nom, valeur) in champs)
            {
                var champ = pipeline.FindProperty(nom);
                if (champ == null)
                    throw new InvalidOperationException($"Réglage du rendu introuvable dans cette version d'Unity : {nom}");
                switch (valeur)
                {
                    case bool b: champ.boolValue = b; break;
                    case int i: champ.intValue = i; break;
                    case float f: champ.floatValue = f; break;
                }
            }
            pipeline.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// Froid, peu coloré, sombre mais lisible : la courbe ACES écrase les hautes lumières comme un film, les ombres
        /// tirent vers le vert-bleu et la peau garde un peu de chaleur.
        /// </summary>
        static void Etalonner()
        {
            var profil = AssetDatabase.LoadAssetAtPath<VolumeProfile>(CheminProfil);
            if (profil == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(CheminProfil));
                profil = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profil, CheminProfil);
            }

            Composant<Tonemapping>(profil).mode.Override(TonemappingMode.ACES);

            var couleurs = Composant<ColorAdjustments>(profil);
            couleurs.postExposure.Override(0f);
            couleurs.contrast.Override(14f);
            couleurs.saturation.Override(-34f);
            couleurs.colorFilter.Override(new Color(0.96f, 1f, 0.985f));

            var blancs = Composant<WhiteBalance>(profil);
            blancs.temperature.Override(-7f);
            blancs.tint.Override(-5f);

            var tons = Composant<ShadowsMidtonesHighlights>(profil);
            tons.shadows.Override(new Vector4(0.90f, 1.02f, 1.06f, -0.015f));
            tons.midtones.Override(new Vector4(0.99f, 1.01f, 0.985f, 0f));
            tons.highlights.Override(new Vector4(1.05f, 1f, 0.92f, 0f));

            var eclat = Composant<Bloom>(profil);
            eclat.threshold.Override(1.05f);
            eclat.intensity.Override(0.42f);
            eclat.scatter.Override(0.74f);
            eclat.clamp.Override(40f);
            eclat.highQualityFiltering.Override(true);
            var salissure = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Projet/Modeles/Effets/VerreSale.png");
            if (salissure != null)
            {
                eclat.dirtTexture.Override(salissure);
                eclat.dirtIntensity.Override(2.4f);
            }

            var flou = Composant<MotionBlur>(profil);
            flou.mode.Override(MotionBlurMode.CameraOnly);
            flou.quality.Override(MotionBlurQuality.Low);
            flou.intensity.Override(0.25f);
            flou.clamp.Override(0.035f);

            Composant<ScreenSpaceAmbientOcclusionVolumeOverride>(profil).SetAllOverridesTo(true);
            var reflets = Composant<ScreenSpaceReflectionVolumeSettings>(profil);
            reflets.mode.Override(ScreenSpaceReflectionVolumeSettings.ReflectionMode.OpaquesOnly);
            reflets.minimumSmoothness.Override(0.42f);
            reflets.smoothnessFadeStart.Override(0.62f);
            reflets.maxRayLength.Override(22f);

            var brume = Composant<FogVolumeComponent>(profil);
            brume.volumetricFogEnabled.Override(true);
            brume.analyticFogEnabled.Override(true);
            brume.volumetricFogAlbedo.Override(new Color(0.78f, 0.82f, 0.84f));
            brume.anisotropy.Override(0.42f);
            brume.cutoffDistance.Override(48f);
            brume.multipleScatteringIntensity.Override(0.35f);
            brume.volumetricFogDensityTextureTiling.Override(1f / 17f);
            brume.volumetricFogDensityMode.Override(VolumetricFogDensityMode.Height);

            Composant<ReglageCameraCorps>(profil).force.Override(0.7f);
            EditorUtility.SetDirty(profil);
        }

        static T Composant<T>(VolumeProfile profil) where T : VolumeComponent
        {
            if (profil.TryGet(out T composant))
                return composant;
            composant = profil.Add<T>();
            composant.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(composant, profil);
            return composant;
        }

        static T Charger<T>(string chemin) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(chemin);
            return asset != null ? asset : throw new FileNotFoundException($"Asset introuvable : {chemin}");
        }
    }
}
