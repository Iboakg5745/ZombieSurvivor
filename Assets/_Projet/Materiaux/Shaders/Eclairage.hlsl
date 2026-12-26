#ifndef ZOMBIE_ECLAIRAGE
#define ZOMBIE_ECLAIRAGE

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

// Éclairage indirect calculé au chargement de la map (EclairageIndirect.cs). Une cellule fait environ un mètre.
TEXTURE3D(_VolumeCiel);     // part du ciel visible : moyenne, puis sens (x, y, z)
TEXTURE3D(_VolumeLampes);   // lumière des lampes et de la lune, renvoyée par le décor
TEXTURE3D(_VolumeCourant);  // même chose pour les lampes électriques, éteintes tant qu'il n'y a pas de courant
float4 _VolumeOrigine;      // xyz : coin du volume, w : 1 s'il y en a un
float4 _VolumeEchelle;      // xyz : 1 / taille du volume
half4 _VolumeCourantForce;  // x : 1 avec le courant, y : lumière minimale
half _ForceRebonds;         // 0 : sans les rebonds des lampes
half _Humidite;             // 0 : sec, 1 : il pleut depuis des heures

struct Indirect
{
    half3 diffus;
    half ciel;      // part du ciel visible au-dessus de ce point
    half reflet;    // part du ciel visible dans la direction du reflet
};

float4 _Eclair; // xyz : direction de la salve, w : force

float _LampeSoi; // 1 : la lampe du joueur est allumée

/// La lampe est contre la poitrine : sans cela, ses propres bras et son arme seraient blancs.
half ProcheDeLaLampe(float3 position)
{
    return lerp(1.0, lerp(0.10, 1.0, smoothstep(0.35, 1.9, distance(position, GetCameraPositionWS()))), _LampeSoi);
}

Indirect LireIndirect(float3 position, half3 normale, half3 vue)
{
    Indirect i;
    i.diffus = EvaluateAmbientProbe(normale);
    i.ciel = 1.0;
    i.reflet = 1.0;
    if (_VolumeOrigine.w < 0.5)
        return i;

    // Un peu en avant de la surface : on ne lit pas l'autre côté du mur.
    float3 uvw = (position + normale * 0.45 + vue * 0.15 - _VolumeOrigine.xyz) * _VolumeEchelle.xyz;
    // Hors du volume, au loin, le ciel est entier.
    float3 dehors = max(-uvw, uvw - 1.0);
    half dedans = saturate(1.0 - max(max(dehors.x, dehors.y), dehors.z) * 12.0);

    half4 ouverture = SAMPLE_TEXTURE3D_LOD(_VolumeCiel, sampler_LinearClamp, uvw, 0);
    ouverture = lerp(half4(1.0, 0.0, 0.0, 0.0), ouverture, dedans);
    i.ciel = saturate(ouverture.x + ouverture.z);
    i.reflet = saturate(ouverture.x + dot(ouverture.yzw, reflect(-vue, normale)));
    i.diffus *= saturate(ouverture.x + dot(ouverture.yzw, normale));
    // Lueur d'une salve à l'horizon : tout ce qui voit le ciel de ce côté s'éclaire un instant.
    i.diffus += half3(1.0, 0.66, 0.40) * (_Eclair.w * 0.11 * i.ciel * saturate(0.45 + 0.55 * dot(normale, _Eclair.xyz)));
    i.diffus += _VolumeCourantForce.y * half3(0.55, 0.70, 1.0) * (0.75 + 0.25 * normale.y);
    if (_ForceRebonds > 0.0)
    {
        half3 lampes = SAMPLE_TEXTURE3D_LOD(_VolumeLampes, sampler_LinearClamp, uvw, 0).rgb;
        lampes += SAMPLE_TEXTURE3D_LOD(_VolumeCourant, sampler_LinearClamp, uvw, 0).rgb * _VolumeCourantForce.x;
        i.diffus += lampes * (_ForceRebonds * dedans);
    }
    return i;
}

/// Remplace la lumière ambiante d'Unity par la nôtre. GlobalIllumination multiplie le diffus et le reflet par la même
/// occlusion : le diffus est divisé d'avance par la part propre au reflet.
void AppliquerIndirect(inout InputData entree, inout SurfaceData surface, Indirect indirect)
{
    half reflet = max(indirect.reflet, 0.06);
    entree.bakedGI = indirect.diffus / reflet;
    surface.occlusion *= reflet;
}

URP_LIGHT_ACCUM4 EclairerSurface(InputData entree, SurfaceData surface)
{
    return UniversalFragmentPBR(entree, surface, false, true, false, false, true, false, true);
}

/// Même signature que UniversalFragmentPBR : les shaders bâtis sur les passes de Lit l'appellent à sa place.
URP_LIGHT_ACCUM4 EclairerObjet(InputData entree, SurfaceData surface, bool speculaire, bool eclats, bool premultiplie, bool vernis,
    bool ombres, bool transparent, bool reflets)
{
    surface.albedo *= ProcheDeLaLampe(entree.positionWS);
    AppliquerIndirect(entree, surface, LireIndirect(entree.positionWS, entree.normalWS, entree.viewDirectionWS));
    return UniversalFragmentPBR(entree, surface, speculaire, eclats, premultiplie, vernis, ombres, transparent, reflets);
}

/// Données de lumière d'un point, pour nos propres passes.
InputData PreparerEntree(float4 positionCS, float3 positionWS, half3 normaleWS)
{
    InputData entree = (InputData)0;
    entree.positionWS = positionWS;
    entree.positionCS = positionCS;
    entree.normalWS = normaleWS;
    entree.viewDirectionWS = GetWorldSpaceNormalizeViewDir(positionWS);
    entree.shadowCoord = MainLightShadowsAvailable() ? TransformWorldToShadowCoord(positionWS, false) : float4(0, 0, 0, 0);
    entree.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(positionCS);
    entree.shadowMask = half4(1, 1, 1, 1);
    entree.preExposureMultiplier = GetPreExposureMultiplier();
    return entree;
}

half4 Terminer(URP_LIGHT_ACCUM4 couleur, InputData entree, float4 positionCS)
{
    return half4(ClampExposed(entree.preExposureMultiplier * BlendDistanceFog(couleur.rgb, positionCS)), 1.0);
}

#endif
