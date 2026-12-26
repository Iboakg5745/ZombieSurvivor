// Halo qui montre où porter la main, visible à travers l'arme mais léger.
Shader "Projet/Vr/Repere"
{
    Properties
    {
        [HDR] _BaseColor ("Couleur", Color) = (1, 0.72, 0.3, 0.75)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+100" "RenderType" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Blend SrcAlpha One
            ZTest Always
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex Sommet
            #pragma fragment Fragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
            CBUFFER_END

            struct Entree
            {
                float4 position : POSITION;
                float3 normale : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Sortie
            {
                float4 position : SV_POSITION;
                float3 normale : TEXCOORD0;
                float3 vue : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Sortie Sommet(Entree entree)
            {
                Sortie sortie;
                UNITY_SETUP_INSTANCE_ID(entree);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(sortie);
                float3 monde = TransformObjectToWorld(entree.position.xyz);
                sortie.position = TransformWorldToHClip(monde);
                sortie.normale = TransformObjectToWorldNormal(entree.normale);
                sortie.vue = GetWorldSpaceViewDir(monde);
                return sortie;
            }

            half4 Fragment(Sortie entree) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(entree);
                half face = saturate(dot(normalize(entree.normale), normalize(entree.vue)));
                half anneau = smoothstep(0.0, 0.35, face) * smoothstep(0.95, 0.45, face);
                half battement = 0.65 + 0.35 * sin(_Time.y * 5.0);
                return half4(_BaseColor.rgb, _BaseColor.a * saturate(anneau + 0.15 * smoothstep(0.0, 0.3, face)) * battement);
            }
            ENDHLSL
        }
    }
}
