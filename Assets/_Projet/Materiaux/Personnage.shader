// Lit d'URP, dont seule la surface change : chaque personnage tire ses couleurs de la valeur propre à son rendu
// (SkinnedMeshRenderer.SetShaderUserValue, composée par AspectPersonnage). Un seul matériau suffit donc pour tous,
// et le SRP Batcher reste actif. La partie entière de l'UV horizontale donne la zone de teinte.
Shader "ZombieSurvivor/Personnage"
{
    Properties
    {
        [MainTexture] _BaseMap("Couleur", 2D) = "white" {}
        [Normal] _BumpMap("Normales", 2D) = "bump" {}
        [NoScaleOffset] _MasquePersonnage("Masque : sang, saleté, lissage", 2D) = "gray" {}
        [MainColor] _BaseColor("Teinte générale", Color) = (1, 1, 1, 1)

        // Attendues par les passes de Lit, sans réglage utile ici.
        [HideInInspector] _BumpScale("", Float) = 1
        [HideInInspector] _Cutoff("", Float) = 0.5
        [HideInInspector] _Smoothness("", Float) = 0
        [HideInInspector] _Metallic("", Float) = 0
        [HideInInspector] _Cull("", Float) = 2
        [HideInInspector] _AlphaToMask("", Float) = 0
        [HideInInspector] _AddPrecomputedVelocity("", Float) = 0
        [HideInInspector] _XRMotionVectorsPass("", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "Lit" }
        LOD 300

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex LitPassVertex
            #pragma fragment LitPassFragment

            #pragma shader_feature_local _NORMALMAP

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _LIGHT_FALLOFF_QUADRATIC
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _SCREEN_SPACE_IRRADIANCE
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fragment _ _VOLUMETRIC_FOG
            #pragma multi_compile_fragment _FOG_ANALYTIC _FOG_VOLUMETRIC
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _EXPOSURE
            #include_with_pragmas "Packages/com.unity.render-pipelines.core/ShaderLibrary/FoveatedRenderingKeywords.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #pragma multi_compile_fragment _ DEBUG_DISPLAY
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer

            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"

            TEXTURE2D(_MasquePersonnage);

            #define ZONE_TISSU 1
            #define ZONE_PEAU 2
            #define ZONE_BRASSARD 3
            #define ZONE_VISAGE 4

            // Couleurs de brassard, assez différentes pour se reconnaître de loin.
            static const half3 k_Accents[8] =
            {
                half3(0.55, 0.03, 0.02), half3(0.02, 0.12, 0.50), half3(0.75, 0.42, 0.02), half3(0.03, 0.28, 0.06),
                half3(0.72, 0.72, 0.68), half3(0.60, 0.16, 0.01), half3(0.22, 0.03, 0.30), half3(0.01, 0.30, 0.34)
            };

            static const half3 k_Carnations[8] =
            {
                half3(1.00, 1.00, 1.00), half3(0.80, 0.72, 0.66), half3(1.06, 1.00, 0.97), half3(0.55, 0.45, 0.38),
                half3(0.92, 0.88, 0.80), half3(0.70, 0.60, 0.52), half3(1.00, 0.92, 0.88), half3(0.38, 0.29, 0.24)
            };

            void SurfacePersonnage(float2 uv, out SurfaceData surface)
            {
                uint aspect = unity_RendererUserValue;
                uint zone = (uint)uv.x;
                if (zone == ZONE_VISAGE)
                    uv.x += 0.25 * ((aspect >> 27) & 3);

                half3 couleur = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb * _BaseColor.rgb;
                half3 masque = SAMPLE_TEXTURE2D(_MasquePersonnage, sampler_BaseMap, uv).rgb;
                half lissage = masque.b;

                if (zone == ZONE_TISSU)
                {
                    half3 teinte = half3(aspect & 31, (aspect >> 5) & 31, (aspect >> 10) & 31) / 31.0;
                    couleur *= teinte * teinte * 2.0; // rangée en racine carrée ; le tissu peint vaut environ un demi
                }
                else if (zone == ZONE_BRASSARD)
                    couleur *= k_Accents[(aspect >> 15) & 7];
                else if (zone == ZONE_PEAU || zone == ZONE_VISAGE)
                    couleur *= k_Carnations[(aspect >> 18) & 7];

                // Le masque est étalé entre 0 et 1 : un seuil garde exactement la part voulue de la surface.
                half salete = ((aspect >> 24) & 7) / 7.0;
                half boue = smoothstep(1.0 - salete, 1.55 - 0.75 * salete, masque.g) * 0.80;
                couleur = lerp(couleur, half3(0.075, 0.052, 0.031), boue);
                lissage = lerp(lissage, 0.05, boue);

                half propre = 1.0 - 0.24 * ((aspect >> 21) & 7) / 7.0;
                half croute = smoothstep(propre - 0.07, propre, masque.r) * step(propre, 0.99);
                half tache = smoothstep(propre, propre + 0.045, masque.r);
                couleur *= lerp(half3(1.0, 1.0, 1.0), half3(0.62, 0.38, 0.34), croute);
                couleur = lerp(couleur, half3(0.052, 0.0035, 0.0025), tache * 0.92);
                lissage = lerp(lissage, 0.38, tache);

                surface = (SurfaceData)0;
                surface.albedo = couleur;
                surface.alpha = 1.0;
                surface.smoothness = lissage;
                surface.normalTS = SampleNormal(uv);
                surface.occlusion = 1.0; // déjà peinte dans la couleur
            }

            #define InitializeStandardLitSurfaceData SurfacePersonnage
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
            ENDHLSL
        }

        // Mêmes variables que Lit : ces passes gardent le SRP Batcher.
        UsePass "Universal Render Pipeline/Lit/SHADOWCASTER"
        UsePass "Universal Render Pipeline/Lit/DEPTHONLY"
        UsePass "Universal Render Pipeline/Lit/DEPTHNORMALS"
        UsePass "Universal Render Pipeline/Lit/MOTIONVECTORS"
        UsePass "Universal Render Pipeline/Lit/XRMOTIONVECTORS"
    }
}
