// Repères posés par les joueurs et cercle d'impact des obus : une couleur vive, au besoin visible à travers le décor.
Shader "ZombieSurvivor/Repere"
{
    Properties
    {
        [HDR] _BaseColor ("Couleur", Color) = (1, 1, 1, 1)
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("Profondeur", Float) = 8
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+50" "RenderType" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZTest [_ZTest]
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex Sommet
            #pragma fragment Fragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _ZTest;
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
                // Un peu plus sombre sur les bords : la forme se lit même sans lumière.
                half face = saturate(dot(normalize(entree.normale), normalize(entree.vue)));
                return half4(_BaseColor.rgb * (0.45 + 0.55 * face), _BaseColor.a);
            }
            ENDHLSL
        }
    }
}
