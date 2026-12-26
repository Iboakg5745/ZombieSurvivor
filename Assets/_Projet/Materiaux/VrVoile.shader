// Voile devant chaque œil : confort, noir et blessures. Le maillage est un simple carré, placé ici dans le repère
// de l'œil : il ne dépend ni de la position de l'objet, ni de celle de la tête, et marche en Single Pass Instanced.
Shader "Projet/Vr/Voile"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Overlay" "RenderType" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Blend One OneMinusSrcAlpha
            ZTest Always
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Sommet
            #pragma fragment Fragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float _Vignette;
            float _Noir;
            float _Rouge;
            float4 _Coups[4];

            struct Entree
            {
                float4 position : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Sortie
            {
                float4 position : SV_POSITION;
                float3 vue : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Sortie Sommet(Entree entree)
            {
                Sortie sortie;
                UNITY_SETUP_INSTANCE_ID(entree);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(sortie);
                sortie.vue = float3(entree.position.xy * 12.0, -1.0);
                sortie.position = mul(UNITY_MATRIX_P, float4(sortie.vue, 1.0));
                return sortie;
            }

            half4 Fragment(Sortie entree) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(entree);
                float3 direction = normalize(entree.vue);
                float angle = degrees(acos(saturate(-direction.z)));
                float2 bord = direction.xy / max(length(direction.xy), 1e-4);

                float rouge = _Rouge * smoothstep(20.0, 52.0, angle);
                for (int i = 0; i < 4; i++)
                    rouge = max(rouge, _Coups[i].z * smoothstep(0.55, 0.95, dot(bord, _Coups[i].xy)) * smoothstep(13.0, 32.0, angle));
                rouge *= 0.8;

                float debut = lerp(75.0, 20.0, saturate(_Vignette));
                float noir = max(_Noir, saturate(_Vignette * 5.0) * smoothstep(debut, debut + 16.0, angle));

                // Le rouge d'abord, le noir par-dessus. Couleurs déjà multipliées par leur opacité.
                half3 couleur = half3(0.32, 0.012, 0.008) * rouge * (1.0 - noir);
                return half4(couleur, 1.0 - (1.0 - rouge) * (1.0 - noir));
            }
            ENDHLSL
        }
    }
}
