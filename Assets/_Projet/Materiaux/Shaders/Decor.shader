// Tout le décor des maps : bois, pierre, métal, toile. Une seule matière pour l'ensemble, choisie sommet par sommet dans
// un tableau de textures : une map entière se dessine en quelques appels.
//
// Sommet : UV0 = position dans la texture, numéro de matière, saleté ; UV1 = place sur la face et demi-tailles de la face,
// en mètres, pour user les arêtes ; couleur = teinte (0,5 : neutre), ombre propre à la pièce.
Shader "ZombieSurvivor/Decor"
{
    Properties
    {
        [NoScaleOffset] _Surfaces("Couleur, hauteur", 2DArray) = "" {}
        [NoScaleOffset] _Reliefs("Normale, ombre, rugosité", 2DArray) = "" {}
        _Relief("Force du relief", Range(0, 2)) = 1
        _Usure("Usure des arêtes", Range(0, 1)) = 0.8
        _Salete("Saleté au pied des murs", Range(0, 1)) = 0.6
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Faces cachées", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "Lit" }
        Cull[_Cull]

        HLSLINCLUDE
        #include "Matieres.hlsl"

        CBUFFER_START(UnityPerMaterial)
        half _Relief;
        half _Usure;
        half _Salete;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float4 tangentOS : TANGENT;
            float4 matiere : TEXCOORD0;
            float4 arete : TEXCOORD1;
            half4 couleur : COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Sommet
            #pragma fragment Pixel

            #pragma multi_compile_fragment _ _DETAILS_FINS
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

            #include "Eclairage.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 positionOS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                half4 tangentWS : TEXCOORD3;
                float4 matiere : TEXCOORD4;
                float4 arete : TEXCOORD5;
                half4 couleur : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Sommet(Attributes i)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_TRANSFER_INSTANCE_ID(i, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.positionOS = i.positionOS.xyz;
                VertexNormalInputs n = GetVertexNormalInputs(i.normalOS, i.tangentOS);
                o.normalWS = n.normalWS;
                o.tangentWS = half4(n.tangentWS, i.tangentOS.w * GetOddNegativeScale());
                o.matiere = i.matiere;
                o.arete = i.arete;
                o.couleur = i.couleur;
                return o;
            }

            half4 Pixel(Varyings i, bool endroit : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                half3 vue = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half3 normale = normalize(i.normalWS) * (endroit ? 1.0 : -1.0);
                half3x3 repere = half3x3(i.tangentWS.xyz, cross(normale, i.tangentWS.xyz) * i.tangentWS.w, normale);
                float2 uv = i.matiere.xy;
                float couche = floor(i.matiere.z + 0.5);
                float2 dx = ddx(uv), dy = ddy(uv);
                float eloignement = distance(i.positionWS, GetCameraPositionWS());

                #if defined(_DETAILS_FINS)
                half force = saturate(1.6 - eloignement * 0.13);
                if (force > 0.0)
                    uv = Parallaxe(uv, couche, mul(repere, vue), dx, dy, force);
                #endif

                Matiere m = LireMatiere(uv, couche, dx, dy);
                m.couleur *= i.couleur.rgb * 2.0;

                // Grandes taches : aucune surface n'a partout la même teinte.
                half large = Nuage(i.positionOS.xz * 0.37 + i.positionOS.y * float2(0.31, 0.23));
                m.couleur *= 0.72 + 0.56 * large;
                m.rugosite = saturate(m.rugosite + (large - 0.5) * 0.16);

                // Arêtes usées : la matière claire ressort, en éclats irréguliers.
                half2 marge = i.arete.zw - abs(i.arete.xy);
                half bord = min(marge.x, marge.y);
                if (bord < 0.09)
                {
                    half grain = Turbulence(i.positionOS * 19.0);
                    half usure = _Usure * saturate(1.0 - bord / (0.006 + 0.055 * grain * grain)) * step(i.arete.z, 50.0);
                    usure *= smoothstep(0.30, 0.62, large + grain * 0.35);
                    half metal = k_Metal[(uint)couche];
                    m.couleur = lerp(m.couleur, lerp(m.couleur * 1.75 + 0.012, half3(0.36, 0.35, 0.33), metal), usure);
                    m.rugosite = lerp(m.rugosite, lerp(saturate(m.rugosite + 0.10), 0.32, metal), usure);
                    m.metal = max(m.metal, usure * metal);
                    m.normaleTS.xy *= 1.0 - 0.6 * usure;
                }

                Indirect indirect = LireIndirect(i.positionWS, normale, vue);

                // Boue séchée, remontée depuis le sol et retenue dans les creux.
                half boue = saturate(i.matiere.w) * _Salete;
                boue = smoothstep(1.0 - boue, 1.35 - boue, large * 0.6 + (1.0 - m.hauteur) * 0.55);
                m.couleur = lerp(m.couleur, half3(0.052, 0.039, 0.028) * (0.7 + 0.6 * m.hauteur), boue * 0.85);
                m.rugosite = lerp(m.rugosite, 0.88, boue * 0.8);
                m.metal *= 1.0 - boue;

                // Pluie : tout ce qui voit le ciel est mouillé, surtout ce qui est à plat.
                half eau = _Humidite * smoothstep(0.35, 0.8, indirect.ciel) * saturate(0.45 + 0.55 * normale.y + 0.35 * (large - 0.5));
                Mouiller(m, eau);

                m.normaleTS.xy *= _Relief;
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = m.couleur;
                surface.metallic = m.metal;
                surface.smoothness = 1.0 - m.rugosite;
                surface.normalTS = m.normaleTS;
                surface.occlusion = m.ombre * i.couleur.a;
                surface.alpha = 1.0;

                InputData entree = PreparerEntree(i.positionCS, i.positionWS, normalize(mul(m.normaleTS, repere)));
                AppliquerIndirect(entree, surface, indirect);
                return Terminer(EclairerSurface(entree, surface), entree, i.positionCS);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Sommet
            #pragma fragment Pixel
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "PasseOmbre.hlsl"

            float4 Sommet(Attributes i) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(i);
                return PositionOmbre(i.positionOS.xyz, i.normalOS);
            }

            half4 Pixel() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Sommet
            #pragma fragment Pixel
            #pragma multi_compile_instancing

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Sommet(Attributes i)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                return o;
            }

            half Pixel(Varyings i) : SV_Target { return i.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Sommet
            #pragma fragment Pixel
            #pragma multi_compile_instancing
            #pragma multi_compile _ _WRITE_SMOOTHNESS

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 normalWS : TEXCOORD0;
                float4 matiere : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Sommet(Attributes i)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.matiere = i.matiere;
                return o;
            }

            half4 Pixel(Varyings i, bool endroit : SV_IsFrontFace) : SV_Target
            {
                half lissage = 0.0;
                #if defined(_WRITE_SMOOTHNESS)
                lissage = 1.0 - SAMPLE_TEXTURE2D_ARRAY(_Reliefs, sampler_Reliefs, i.matiere.xy, floor(i.matiere.z + 0.5)).a;
                #endif
                return half4(normalize(i.normalWS) * (endroit ? 1.0 : -1.0), lissage);
            }
            ENDHLSL
        }
    }
}
