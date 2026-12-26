// Mesure de la lumière et défauts d'une petite caméra portée. Voir CameraCorps.cs.
Shader "Hidden/ZombieSurvivor/CameraCorps"
{
    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
    ENDHLSL

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Blend Off Cull Off

        Pass
        {
            Name "Mesure"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Mesurer

            // Seize lectures par case : une petite lampe ne doit pas faire sauter la mesure d'une image à l'autre.
            float2 Mesurer(Varyings entree) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(entree);
                float2 pas = float2(1.0 / 16.0, 1.0 / 9.0) * 0.25;
                float2 somme = 0.0;
                for (int y = 0; y < 4; y++)
                {
                    for (int x = 0; x < 4; x++)
                    {
                        float2 uv = entree.texcoord + (float2(x, y) - 1.5) * pas;
                        float3 couleur = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0).rgb;
                        float ciel = SampleSceneDepth(uv) <= 0.00001 ? 0.12 : 1.0;
                        somme += float2(log2(max(dot(couleur, float3(0.2126, 0.7152, 0.0722)), 0.0004)), 1.0) * ciel;
                    }
                }
                return somme / 16.0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "Objectif"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Filmer

            float4 _Objectif;   // courbure, franges, bords sombres, netteté
            float4 _Capteur;    // grain, deux hasards par image, blessure
            float4 _Glissement; // décalage des lignes du bas par rapport à celles du haut

            float Hasard(float2 p)
            {
                float3 q = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            half3 Lire(float2 uv) { return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0).rgb; }

            half4 Filmer(Varyings entree) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(entree);
                float2 taille = _BlitTexture_TexelSize.zw;
                float aspect = taille.x * _BlitTexture_TexelSize.y;
                float2 p = (entree.texcoord - 0.5) * float2(aspect, 1.0);
                float r2 = dot(p, p);
                float coin = 0.25 * (aspect * aspect + 1.0);

                // Objectif large : les coins restent à leur place, le centre grossit un peu.
                float echelle = (1.0 + _Objectif.x * r2) / (1.0 + _Objectif.x * coin);
                float2 versSource = echelle / float2(aspect, 1.0);
                float2 uv = 0.5 + p * versSource;
                uv += _Glissement.xy * (entree.texcoord.y - 0.5);

                float bord = saturate(r2 / coin);
                float2 frange = p / float2(aspect, 1.0) * (_Objectif.y * bord);
                half3 couleur;
                couleur.g = Lire(uv).g;
                couleur.r = Lire(uv - frange).r;
                couleur.b = Lire(uv + frange).b;

                // Le bord d'un petit objectif est mou ; le centre, lui, est rendu trop net par la caméra.
                float2 pixel = _BlitTexture_TexelSize.xy * (1.0 + 1.6 * bord);
                half3 autour = (Lire(uv + float2(pixel.x, pixel.y)) + Lire(uv + float2(-pixel.x, pixel.y))
                    + Lire(uv + float2(pixel.x, -pixel.y)) + Lire(uv + float2(-pixel.x, -pixel.y))) * 0.25;
                couleur += (couleur - autour) * (_Objectif.w * (1.0 - 2.1 * bord));

                float ombre = 1.0 - _Objectif.z * smoothstep(0.18, 1.12, bord + 0.10 * bord * bord);
                couleur *= ombre;

                // Bruit du capteur : fin sur la lumière, plus large sur la couleur, fort dans le noir.
                float2 grain = floor(entree.texcoord * taille / max(1.0, taille.y / 1080.0));
                float2 image = _Capteur.yz * 917.0;
                half lumiere = dot(couleur, half3(0.2126, 0.7152, 0.0722));
                half fin = Hasard(grain + image) + Hasard(grain * 1.31 + image.yx) - 1.0;
                half3 large = half3(Hasard(floor(grain * 0.5) + image), Hasard(floor(grain * 0.5) + image + 31.7), Hasard(floor(grain * 0.5) + image + 71.3)) - 0.5;
                half gain = _Capteur.x * (0.35 + 0.65 * saturate(1.0 - lumiere * 1.7));
                couleur += (fin + large * 0.55) * gain * (0.30 + sqrt(saturate(lumiere)));

                // Blessé : les bords s'assombrissent et rougissent.
                half mal = _Capteur.w * smoothstep(0.05, 0.95, bord);
                couleur = lerp(couleur, half3(lumiere * 0.55 + 0.015, 0.0, 0.0), mal * 0.85);
                return half4(max(couleur, 0.0), 1.0);
            }
            ENDHLSL
        }
    }
}
