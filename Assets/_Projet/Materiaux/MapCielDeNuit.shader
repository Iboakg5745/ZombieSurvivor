// Ciel de nuit des maps, sans aucune texture : lune voilée, nuages épais éclairés par derrière, étoiles dans les trouées.
// Les couleurs viennent de l'ambiance de la map (AmbianceAppliquee). Les éclairs de l'artillerie, au loin, éclairent
// le bas des nuages (_Eclair, posé par le code). Compatible Single Pass Instanced.
Shader "ZombieSurvivor/Ciel de nuit"
{
    Properties
    {
        _Ciel ("Ciel", Color) = (0.06, 0.08, 0.13, 1)
        _Horizon ("Horizon (couleur du brouillard)", Color) = (0.10, 0.13, 0.17, 1)
        _Astre ("Lune", Color) = (0.62, 0.73, 0.88, 1)
        _VersAstre ("Direction de la lune", Vector) = (0.4, 0.6, 0.7, 0)
        _Couverture ("Couverture nuageuse", Range(0, 1)) = 0.55
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Sommet
            #pragma fragment Pixel
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Shaders/Bruits.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float4 _Ciel;
            float4 _Horizon;
            float4 _Astre;
            float4 _VersAstre;
            float _Couverture;
            CBUFFER_END
            float4 _Eclair; // xyz : direction de l'éclair, w : force

            struct Entree
            {
                float4 position : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Sortie
            {
                float4 ecran : SV_POSITION;
                float3 direction : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Sortie Sommet(Entree entree)
            {
                Sortie sortie = (Sortie)0;
                UNITY_SETUP_INSTANCE_ID(entree);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(sortie);
                sortie.ecran = TransformObjectToHClip(entree.position.xyz);
                sortie.direction = entree.position.xyz;
                return sortie;
            }

            float3 Etoiles(float3 direction)
            {
                float3 p = direction * 90.0;
                float3 case_ = floor(p) + 200.0;
                float a = Hacher(case_), b = Hacher(case_ + 31.7), c = Hacher(case_ + 77.1);
                float distance = length(frac(p) - 0.5 - (float3(a, b, c) - 0.5) * 0.7);
                float eclat = smoothstep(0.07, 0.0, distance) * step(frac(a * 17.3), 0.16) * (0.12 + 0.88 * c * c * c);
                return eclat * lerp(float3(1.0, 0.86, 0.72), float3(0.76, 0.86, 1.0), b);
            }

            /// Épaisseur des nuages. Un bruit déforme l'autre : les bords s'effilochent.
            float Nuages(float2 p, float t)
            {
                float2 vague = float2(Bruit(p * 0.9 + t), Bruit(p * 0.9 + 19.0 - t)) - 0.5;
                p += vague * 0.9;
                float total = Bruit(p) * 0.50 + Bruit(p * 2.07 + 11.0 + t) * 0.25 + Bruit(p * 4.31 - t * 2.0) * 0.14;
                return total + (1.0 - abs(Bruit(p * 9.1 + 3.0) * 2.0 - 1.0)) * 0.11;
            }

            float4 Pixel(Sortie sortie) : SV_Target
            {
                float3 direction = normalize(sortie.direction);
                float3 versAstre = normalize(_VersAstre.xyz);
                float hauteur = direction.y;
                float proche = saturate(dot(direction, versAstre));

                float3 couleur = lerp(_Horizon.rgb, _Ciel.rgb, smoothstep(0.0, 0.5, hauteur));
                couleur += Etoiles(direction) * 0.6 * smoothstep(0.06, 0.4, hauteur) * (1.0 - 0.9 * pow(proche, 24.0));

                // La lune, avec ses taches.
                float3 droite = normalize(cross(float3(0, 1, 0), versAstre));
                float2 disque = float2(dot(direction, droite), dot(direction, cross(versAstre, droite))) / 0.0125;
                float rayon = length(disque);
                float taches = smoothstep(0.30, 0.62, Nuage(disque * 1.7 + 4.0));
                float3 lune = lerp(float3(0.66, 0.68, 0.70), float3(1.25, 1.22, 1.16), taches) * (1.0 - 0.25 * rayon * rayon) * 1.6;
                couleur = lerp(couleur, lune, smoothstep(1.0, 0.94, rayon) * step(0.5, proche));
                couleur += _Astre.rgb * (0.05 * pow(proche, 12.0) + 0.20 * pow(proche, 400.0));

                // Deux couches de nuages : les hautes voilent la lune, les basses filent plus vite.
                float2 plan = direction.xz / (max(hauteur, 0.0) + 0.16);
                float t = _Time.y * 0.006;
                float epais = Nuages(plan * 0.85 + float2(t, t * 0.4), t * 0.8);
                float couvert = smoothstep(0.78 - 0.52 * _Couverture, 1.02 - 0.42 * _Couverture, epais) * smoothstep(-0.02, 0.16, hauteur);
                // Vers la lune, on lit l'épaisseur entre elle et nous : le bord d'un nuage s'allume, son cœur reste noir.
                float2 planAstre = versAstre.xz / (versAstre.y + 0.16);
                float devant = Nuages((plan + (planAstre - plan) * 0.10) * 0.85 + float2(t, t * 0.4), t * 0.8);
                float lisere = saturate((epais - devant) * 3.2 + 0.35) * (1.0 - 0.75 * couvert);
                float halo = pow(proche, 5.0);
                float3 nuage = lerp(_Horizon.rgb * 0.85, _Ciel.rgb * 0.55, smoothstep(0.02, 0.5, hauteur)) * (0.65 + 0.55 * epais);
                nuage += _Astre.rgb * (0.028 + 0.55 * halo * lisere + 0.30 * pow(proche, 40.0) * (1.0 - 0.6 * couvert));

                // Une lueur de départ de coup ou une fusée, très loin.
                float versEclair = saturate(dot(direction, _Eclair.xyz));
                float lueur = _Eclair.w * (pow(versEclair, 6.0) * 0.35 + pow(versEclair, 60.0)) * smoothstep(0.42, 0.0, hauteur);
                nuage += float3(1.0, 0.62, 0.34) * lueur * (0.4 + epais);
                couleur += float3(1.0, 0.62, 0.34) * lueur * 0.5;

                couleur = lerp(couleur, nuage, couvert * 0.96);
                couleur = lerp(couleur, _Horizon.rgb * (1.0 + lueur), smoothstep(0.10, -0.03, hauteur));
                return float4(couleur, 1.0);
            }
            ENDHLSL
        }
    }
}
