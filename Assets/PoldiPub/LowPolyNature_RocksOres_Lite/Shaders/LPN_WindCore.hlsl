// Low Poly Nature - wind deformation shared by the Built-in and URP sub shaders.
// Vertex color mask baked into every model:
//   R = bend weight (0 at the ground -> 1 at the top)
//   G = leaf flutter (1 on foliage / flowers)
//   B = per-cluster phase (0..1)
#ifndef LPN_WIND_CORE_INCLUDED
#define LPN_WIND_CORE_INCLUDED

// Set by the LPNWind component: x = strength, y = speed, zw = direction (XZ).
// _LPN_WindEnabled > 0.5 overrides the material values.
float4 _LPN_Wind;
float _LPN_WindEnabled;

float3 LPN_WindOffset(float3 positionOS, float4 mask, float3 originWS, float3x3 worldToObject, float time,
                      float strength, float speed, float2 dir, float bendAmount, float flutterAmount)
{
    if (_LPN_WindEnabled > 0.5)
    {
        strength *= _LPN_Wind.x;
        speed *= _LPN_Wind.y;
        dir = _LPN_Wind.zw;
    }
    dir = normalize(dir + float2(1e-5, 0));

    float objectPhase = dot(originWS.xz, float2(0.173, 0.119));
    float t = time * speed;

    // Main sway: slow swing plus a gust component, always leaning slightly downwind
    float sway = 0.35 + sin(t * 1.1 + objectPhase) * 0.45 + sin(t * 2.7 + objectPhase * 1.7) * 0.2;
    float3 dirOS = mul(worldToObject, float3(dir.x, 0, dir.y));
    float3 offset = dirOS * (sway * mask.r * bendAmount * strength);

    // Leaf flutter: fast, per-cluster phase
    float phase = mask.b * 6.2831;
    float f = sin(t * 7.0 + phase + positionOS.y * 2.0);
    float g = cos(t * 5.3 + phase * 1.3 + positionOS.x * 2.0);
    offset += float3(f, g * 0.6, g) * (mask.g * flutterAmount * strength);

    return offset;
}

#endif
