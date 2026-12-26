#ifndef ZOMBIE_MATIERES
#define ZOMBIE_MATIERES

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Bruits.hlsl"

// Les trente-deux matières de Outils/Matieres/surfaces.py, dans l'ordre de Surface (Scripts/Maps/Surface.cs).
TEXTURE2D_ARRAY(_Surfaces); // couleur, hauteur
TEXTURE2D_ARRAY(_Reliefs);  // normale, ombre des creux, rugosité
SAMPLER(sampler_Surfaces);
SAMPLER(sampler_Reliefs);   // pour les passes qui ne lisent que le relief

/// Part de métal nu de chaque matière. La rouille et la peinture, plus rugueuses, n'en sont pas.
static const half k_Metal[32] =
{
    0, 0, 0, 0, 0, 0, 0, 0,   0, 0, 0, 0.85, 0, 0, 0, 0,
    0, 0, 0, 0, 1, 0, 0, 0,   0, 0, 0, 0, 0, 0, 0, 0
};

/// Épaisseur du relief de chaque matière, en part de la largeur de sa texture.
static const half k_Epaisseur[32] =
{
    0.035, 0.018, 0.012, 0.022, 0.010, 0.006, 0.040, 0.035,   0.012, 0.004, 0.030, 0.012, 0.008, 0.004, 0.006, 0.003,
    0.010, 0.004, 0.006, 0.006, 0.002, 0.020, 0.040, 0.028,   0.005, 0.006, 0.014, 0.030, 0.022, 0.003, 0.012, 0.008
};

struct Matiere
{
    half3 couleur;
    half hauteur;
    half3 normaleTS;
    half ombre;
    half rugosite;
    half metal;
};

half3 LireNormale(half2 xy)
{
    half2 n = xy * 2.0 - 1.0;
    return half3(n, sqrt(saturate(1.0 - dot(n, n))));
}

Matiere LireMatiere(float2 uv, float couche, float2 dx, float2 dy)
{
    half4 c = SAMPLE_TEXTURE2D_ARRAY_GRAD(_Surfaces, sampler_Surfaces, uv, couche, dx, dy);
    half4 r = SAMPLE_TEXTURE2D_ARRAY_GRAD(_Reliefs, sampler_Surfaces, uv, couche, dx, dy);
    Matiere m;
    m.couleur = c.rgb;
    m.hauteur = c.a;
    m.normaleTS = LireNormale(r.rg);
    m.ombre = r.b;
    m.rugosite = r.a;
    m.metal = k_Metal[(uint)couche] * (1.0 - smoothstep(0.50, 0.72, r.a));
    return m;
}

/// Déplace la lecture selon la hauteur : les creux passent derrière les bosses quand on bouge la tête.
/// Quelques pas suffisent, puis un affinage. S'éteint avec la distance.
float2 Parallaxe(float2 uv, float couche, half3 vueTS, float2 dx, float2 dy, half force)
{
    half epaisseur = k_Epaisseur[(uint)couche] * force;
    if (epaisseur < 0.0008)
        return uv;
    int pas = (int)lerp(14.0, 5.0, saturate(vueTS.z));
    float2 glisse = vueTS.xy / max(vueTS.z, 0.22) * epaisseur / pas;
    float niveau = 1.0, marche = 1.0 / pas, avant = 0.0;
    float hauteur = SAMPLE_TEXTURE2D_ARRAY_GRAD(_Surfaces, sampler_Surfaces, uv, couche, dx, dy).a;
    [loop] for (int i = 0; i < pas && hauteur < niveau; i++)
    {
        avant = niveau - hauteur;
        niveau -= marche;
        uv -= glisse;
        hauteur = SAMPLE_TEXTURE2D_ARRAY_GRAD(_Surfaces, sampler_Surfaces, uv, couche, dx, dy).a;
    }
    float apres = hauteur - niveau;
    return uv + glisse * saturate(apres / max(apres + avant, 1e-4));
}

/// Pluie et embruns : une surface mouillée est plus sombre et plus lisse.
void Mouiller(inout Matiere m, half eau)
{
    half poreux = saturate(m.rugosite * 1.4 - 0.3) * (1.0 - m.metal);
    m.couleur *= lerp(1.0, 0.52, eau * poreux);
    m.rugosite = lerp(m.rugosite, max(m.rugosite * 0.32, 0.07), eau);
}

#endif
