// Ciel de nuit des maps : dégradé vers la brume, lune, étoiles et nuages minces, sans aucune texture.
// Les couleurs viennent de l'ambiance de la map (voir AmbianceAppliquee). Compatible Single Pass Instanced.
Shader "ZombieSurvivor/Ciel de nuit"
{
    Properties
    {
        _Ciel ("Ciel", Color) = (0.06, 0.08, 0.13, 1)
        _Horizon ("Horizon (couleur du brouillard)", Color) = (0.10, 0.13, 0.17, 1)
        _Astre ("Lune", Color) = (0.62, 0.73, 0.88, 1)
        _VersAstre ("Direction de la lune", Vector) = (0.4, 0.6, 0.7, 0)
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex Sommet
            #pragma fragment Pixel
            #include "UnityCG.cginc"

            float4 _Ciel;
            float4 _Horizon;
            float4 _Astre;
            float4 _VersAstre;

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
                Sortie sortie;
                UNITY_SETUP_INSTANCE_ID(entree);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(sortie);
                sortie.ecran = UnityObjectToClipPos(entree.position);
                sortie.direction = entree.position.xyz;
                return sortie;
            }

            float3 Hasard(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.xxy + p.yxx) * p.zyx);
            }

            float Hasard(float2 p)
            {
                float3 q = frac(p.xyx * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float Bruit(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hasard(i), Hasard(i + float2(1, 0)), f.x),
                    lerp(Hasard(i + float2(0, 1)), Hasard(i + float2(1, 1)), f.x), f.y);
            }

            float Nuages(float2 p)
            {
                float total = 0;
                float force = 0.5;
                for (int i = 0; i < 4; i++)
                {
                    total += Bruit(p) * force;
                    p = p * 2.13 + 17.7;
                    force *= 0.5;
                }
                return total;
            }

            // Des points semés dans l'espace, coupés par une sphère : chacun donne un disque d'une taille différente.
            float3 Etoiles(float3 direction)
            {
                float3 p = direction * 62;
                float3 hasard = Hasard(floor(p) + 200);
                float distance = length(frac(p) - 0.5 - (hasard - 0.5) * 0.7);
                float presente = step(frac(hasard.x * 17.3), 0.22);
                float eclat = smoothstep(0.085, 0.01, distance) * presente * (0.25 + 0.75 * hasard.z * hasard.z);
                return eclat * lerp(float3(1, 0.84, 0.68), float3(0.72, 0.84, 1), hasard.y);
            }

            float4 Pixel(Sortie sortie) : SV_Target
            {
                float3 direction = normalize(sortie.direction);
                float3 versAstre = normalize(_VersAstre.xyz);
                float hauteur = direction.y;
                float proche = saturate(dot(direction, versAstre));

                float3 couleur = lerp(_Horizon.rgb, _Ciel.rgb, smoothstep(0.03, 0.6, hauteur));
                couleur += _Astre.rgb * (0.10 * pow(proche, 10) + 0.16 * pow(proche, 90) + 0.35 * pow(proche, 1400));

                float2 plan = direction.xz / (max(hauteur, 0) + 0.18);
                float voile = smoothstep(0.42, 0.78, Nuages(plan * 1.3 + _Time.y * 0.004)) * smoothstep(0.05, 0.3, hauteur);
                couleur += Etoiles(direction) * 0.75 * (1 - voile) * smoothstep(0.10, 0.45, hauteur) * (1 - 0.8 * pow(proche, 30));
                float3 nuage = lerp(_Horizon.rgb, _Ciel.rgb, 0.4) + _Astre.rgb * (0.03 + 0.30 * pow(proche, 14));
                couleur = lerp(couleur, nuage, voile * 0.55);

                // La lune, avec ses taches. Un peu plus grande que la vraie : elle se lit mieux dans un casque.
                float3 droite = normalize(cross(float3(0, 1, 0), versAstre));
                float2 disque = float2(dot(direction, droite), dot(direction, cross(versAstre, droite))) / 0.017;
                float rayon = length(disque);
                float lune = smoothstep(1.0, 0.93, rayon) * step(0.5, proche);
                float3 surface = lerp(float3(0.62, 0.64, 0.66), float3(1, 0.98, 0.94), smoothstep(0.30, 0.62, Nuages(disque * 1.7 + 4)))
                    * (1 - 0.18 * rayon * rayon);
                couleur = lerp(couleur, surface, lune * (1 - 0.45 * voile));
                return float4(couleur, 1);
            }
            ENDCG
        }
    }
}
