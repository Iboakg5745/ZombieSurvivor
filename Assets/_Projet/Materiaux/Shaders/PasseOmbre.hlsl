#ifndef ZOMBIE_OMBRE
#define ZOMBIE_OMBRE

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

float3 _LightDirection;
float3 _LightPosition;

float4 PositionOmbre(float3 positionOS, float3 normaleOS)
{
    float3 position = TransformObjectToWorld(positionOS);
    #if _CASTING_PUNCTUAL_LIGHT_SHADOW
    float3 lumiere = normalize(_LightPosition - position);
    #else
    float3 lumiere = _LightDirection;
    #endif
    return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(position, TransformObjectToWorldNormal(normaleOS), lumiere)));
}

#endif
