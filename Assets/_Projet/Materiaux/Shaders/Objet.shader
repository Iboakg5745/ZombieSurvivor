// Lit d'URP avec notre lumière indirecte : armes, objets tenus et accessoires qui ont leurs propres textures.
Shader "ZombieSurvivor/Objet"
{
    Properties
    {
        [MainTexture] _BaseMap("Couleur", 2D) = "white" {}
        [MainColor] _BaseColor("Teinte", Color) = (1, 1, 1, 1)
        [Normal] _BumpMap("Normales", 2D) = "bump" {}
        _BumpScale("Force du relief", Float) = 1
        _MetallicGlossMap("Métal (R), lissage (A)", 2D) = "white" {}
        _OcclusionMap("Ombre des creux (G)", 2D) = "white" {}
        _OcclusionStrength("Force de l'ombre", Range(0, 1)) = 1
        _Smoothness("Lissage", Range(0, 1)) = 0.5
        _Metallic("Métal", Range(0, 1)) = 0
        _Cutoff("Découpe", Range(0, 1)) = 0.5
        [HDR] _EmissionColor("Lueur", Color) = (0, 0, 0, 1)
        [NoScaleOffset] _EmissionMap("Lueur", 2D) = "white" {}
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Faces cachées", Float) = 2

        // Attendues par les passes de Lit.
        [HideInInspector] _SmoothnessTextureChannel("", Float) = 0
        [HideInInspector] _DetailAlbedoMap("", 2D) = "linearGrey" {}
        [HideInInspector] _DetailAlbedoMapScale("", Float) = 1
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
            Cull[_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex LitPassVertex
            #pragma fragment LitPassFragment

            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma shader_feature_local_fragment _EMISSION
            #pragma shader_feature_local_fragment _METALLICSPECGLOSSMAP
            #pragma shader_feature_local_fragment _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A
            #pragma shader_feature_local_fragment _OCCLUSIONMAP
            #pragma shader_feature_local _ _DETAIL_MULX2

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _LIGHT_FALLOFF_QUADRATIC
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SCREEN_SPACE_REFLECTION
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fragment _ _VOLUMETRIC_FOG
            #pragma multi_compile_fragment _FOG_ANALYTIC _FOG_VOLUMETRIC
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _EXPOSURE
            #include_with_pragmas "Packages/com.unity.render-pipelines.core/ShaderLibrary/FoveatedRenderingKeywords.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Eclairage.hlsl"
            #define UniversalFragmentPBR EclairerObjet
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/SHADOWCASTER"
        UsePass "Universal Render Pipeline/Lit/DEPTHONLY"
        UsePass "Universal Render Pipeline/Lit/DEPTHNORMALS"
        UsePass "Universal Render Pipeline/Lit/MOTIONVECTORS"
        UsePass "Universal Render Pipeline/Lit/XRMOTIONVECTORS"
    }
}
