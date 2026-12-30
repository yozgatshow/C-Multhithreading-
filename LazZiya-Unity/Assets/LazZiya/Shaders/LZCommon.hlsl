#ifndef LZ_COMMON_INCLUDED
#define LZ_COMMON_INCLUDED

// Shared lighting of all "LazZiya/*" shaders. Sky, ambient light and reflections are computed from the
// mood colours that Rendering/Mood.cs sets as globals, so no reflection probe and no baked data is needed.

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

// ------------------------------------------------------------------ globals (Rendering/Mood.cs)
float    _LZ_Wet;          // 0 dry .. 1 wet streets and clothes
float    _LZ_Night;        // 0 day .. 1 night
float    _LZ_Time;         // seconds
float    _LZ_ReflOn;       // 1 = the planar reflection texture is valid
float    _LZ_Emis;         // smoothstep(.3, .85, night): lit windows, signs, lamps
float    _LZ_EnvInt;       // strength of the environment light
half4    _LZ_SkyTop, _LZ_SkyHor, _LZ_SkyGlow;
float4   _LZ_SkyDir;       // xyz towards the sun, w = cloud amount
half4    _LZ_HemiSky, _LZ_HemiGround;
float4x4 _LZ_ReflMatrix;   // world -> uv of _LZ_ReflTex (xy / w)
TEXTURE2D(_LZ_Noise);   SAMPLER(sampler_LZ_Noise);
TEXTURE2D(_LZ_ReflTex); SAMPLER(sampler_LZ_ReflTex);

// ------------------------------------------------------------------ fog: 1 - exp(-(density * depth)^2)
half3 LZ_Fog(half3 color, float3 positionWS)
{
    float f = unity_FogParams.x * max(-TransformWorldToView(positionWS).z, 0.0);
    return lerp(unity_FogColor.rgb, color, half(saturate(exp2(-f * f))));
}

half LZ_FogVisibility(float3 positionWS)
{
    float f = unity_FogParams.x * max(-TransformWorldToView(positionWS).z, 0.0);
    return half(saturate(exp2(-f * f)));
}

// ------------------------------------------------------------------ environment
// The reflections of the game come from a small scene: the sky, a ring of house fronts, warm street lamps and
// the ground. These functions are fitted to that scene after blurring it by roughness.
half3 LZ_EnvDiffuse(half3 n)
{
    half y = n.y;
    half3 c = _LZ_SkyHor.rgb * (0.255 + y * (0.064 - 0.031 * y)) + _LZ_SkyTop.rgb * (0.199 + y * (0.3075 + 0.1085 * y));
    c += _LZ_SkyGlow.rgb * saturate(0.04 + 0.213 * dot(n, half3(_LZ_SkyDir.xyz)));
    c += half3(0.0100, 0.0043, 0.0012) * half(_LZ_Night);
    return c * half(_LZ_EnvInt);
}

half3 LZ_EnvSpecular(half3 r, half rough)
{
    half y = r.y;
    half up = max(y, 0.0);
    half m = pow(up + 0.0001, 0.55);
    half see = saturate((y - 0.08) * 2.94);                                         // above the roofs
    half low = lerp(0.16, 0.30, saturate(y * 8.0 + 0.9));                           // ground, house fronts
    half3 c = _LZ_SkyHor.rgb * lerp(low, 0.8856 - 0.731 * m, see) + _LZ_SkyTop.rgb * (see * (0.074 + 0.731 * m));
    half g = max(dot(r, half3(_LZ_SkyDir.xyz)), 0.0);
    g *= g;
    c += _LZ_SkyGlow.rgb * (g * g * g * 0.86);
    c *= half(_LZ_EnvInt);
    c = lerp(c, LZ_EnvDiffuse(r), smoothstep(0.1, 0.85, rough));

    // street lamps: 18 soft dots around the horizon in three heights, energy kept while roughness blurs them
    float2 a = r.xz / max(length(r.xz), 0.001);
    float2 a2 = float2(a.x * a.x - a.y * a.y, 2.0 * a.x * a.y);                     // twice the angle
    float2 a4 = float2(a2.x * a2.x - a2.y * a2.y, 2.0 * a2.x * a2.y);
    float2 a8 = float2(a4.x * a4.x - a4.y * a4.y, 2.0 * a4.x * a4.y);
    float2 a16 = float2(a8.x * a8.x - a8.y * a8.y, 2.0 * a8.x * a8.y);
    float2 a6 = float2(a4.x * a2.x - a4.y * a2.y, a4.y * a2.x + a4.x * a2.y);
    float2 a18 = float2(a16.x * a2.x - a16.y * a2.y, a16.y * a2.x + a16.x * a2.y);
    float around = dot(a18, float2(-0.2272, -0.9738));                              // 1 in the direction of a lamp
    float s = 0.02 + rough * rough;
    float inv = 1.0 / (s * s);
    float dy = y - 0.108 - dot(a6, float2(-0.0215, 0.0448));
    float dots = 0.000193 * inv * max(1.0, 7.2 * s) * exp(-0.5 * dy * dy * inv + inv * (around - 1.0) * 0.003086);
    return c + half3(1.0, 0.434, 0.117) * half(5.0 * dots * _LZ_Night * _LZ_EnvInt);
}

half3 LZ_Hemisphere(half3 n)
{
    return lerp(_LZ_HemiGround.rgb, _LZ_HemiSky.rgb, 0.5 * n.y + 0.5);
}

// ------------------------------------------------------------------ surface and BRDF
struct LZSurface
{
    half3 albedo;
    half  metallic;
    half  roughness;
    half  occlusion;
    half3 normalWS;
    half  env;             // strength of environment reflections
};

struct LZBrdf
{
    half3 diffuse;
    half3 specular;
    half  roughness;
    float a, a2;
    half  nv;
    half3 n, v;
};

// widens highlights where the surface bends faster than the pixel grid
half LZ_GeometricRoughness(float3 geomNormalWS)
{
    float3 d = max(abs(ddx(geomNormalWS)), abs(ddy(geomNormalWS)));
    return half(max(max(d.x, d.y), d.z));
}

LZBrdf LZ_MakeBrdf(LZSurface s, half3 viewWS, half geometricRoughness)
{
    LZBrdf b;
    b.diffuse = s.albedo * (1.0 - s.metallic);
    b.specular = lerp(half3(0.04, 0.04, 0.04), s.albedo, s.metallic);
    b.roughness = min(max(s.roughness, 0.0525) + geometricRoughness, 1.0);
    b.a = float(b.roughness) * float(b.roughness);
    b.a2 = b.a * b.a;
    b.n = s.normalWS;
    b.v = viewWS;
    b.nv = max(dot(s.normalWS, viewWS), 0.0) + 0.001;
    return b;
}

// GGX, returned without the factor pi: a light of intensity 1 gives albedo * n.l, as everywhere in URP
half3 LZ_Specular(LZBrdf b, half3 l, half nl)
{
    float3 h = SafeNormalize(float3(l) + float3(b.v));
    float nh = saturate(dot(float3(b.n), h));
    float lh = saturate(dot(float3(l), h));
    float d = nh * nh * (b.a2 - 1.0) + 1.0;
    float vis = 0.5 / max(lerp(2.0 * nl * b.nv, float(nl) + b.nv, b.a), 0.0001);
    float t = 1.0 - lh;
    float t2 = t * t;
    float3 f = b.specular + (1.0 - b.specular) * (t2 * t2 * t);
    return half3(min(b.a2 / (d * d) * vis, 1000.0) * f);
}

half3 LZ_Direct(LZBrdf b, half3 l, half3 radiance)
{
    half nl = saturate(dot(b.n, l));
    return radiance * nl * (b.diffuse + LZ_Specular(b, l, nl));
}

half3 LZ_Indirect(LZBrdf b, half occlusion, half envStrength)
{
    // analytic fit of the preintegrated BRDF, with multiple scattering
    half4 r = b.roughness * half4(-1.0, -0.0275, -0.572, 0.022) + half4(1.0, 0.0425, 1.04, -0.04);
    half a004 = min(r.x * r.x, exp2(-9.28 * b.nv)) * r.x + r.y;
    half2 ab = half2(-1.04, 1.04) * a004 + r.zw;
    half3 single = b.specular * ab.x + ab.y;
    half ems = 1.0 - (ab.x + ab.y);
    half3 favg = b.specular + (1.0 - b.specular) * 0.047619;
    half3 multi = single * favg / (1.0 - ems * favg) * ems;
    half3 total = single + multi;
    half3 envDiffuse = LZ_EnvDiffuse(b.n);
    half3 diffuse = b.diffuse * (LZ_Hemisphere(b.n) + envDiffuse * (1.0 - max(max(total.r, total.g), total.b)));

    half3 refl = reflect(-b.v, b.n);
    refl = normalize(lerp(refl, b.n, b.roughness * b.roughness));
    half3 spec = LZ_EnvSpecular(refl, b.roughness) * single + envDiffuse * multi;
    half specOcclusion = saturate(pow(b.nv + occlusion, exp2(-16.0 * b.roughness - 1.0)) - 1.0 + occlusion);
    return diffuse * occlusion + spec * (envStrength * specOcclusion);
}

Light LZ_MainLight(float3 positionWS)
{
    float4 sc = TransformWorldToShadowCoord(positionWS);
    return GetMainLight(sc, positionWS, half4(1.0, 1.0, 1.0, 1.0));
}

// Lamps of the original fade with distance^-1.7 instead of the physical ^-2, which carries their light further
// into the street. 0.645 = 4.3^-0.3: the two curves meet 4.3 m from the lamp.
void LZ_StreetLight(uint i, float3 positionWS, out half3 direction, out half3 radiance)
{
    int index = GetPerObjectLightIndex(i);
    Light l = GetAdditionalPerObjectLight(index, positionWS);
#if USE_STRUCTURED_BUFFER_FOR_LIGHT_DATA
    float3 d = _AdditionalLightsBuffer[index].position.xyz - positionWS;
#else
    float3 d = _AdditionalLightsPosition[index].xyz - positionWS;
#endif
    direction = l.direction;
    radiance = l.color * half(l.distanceAttenuation * (0.645 * pow(max(dot(d, d), 0.01), 0.15)));
}

half3 LZ_Lighting(LZBrdf b, half occlusion, half envStrength, float3 positionWS)
{
    Light sun = LZ_MainLight(positionWS);
    half3 c = LZ_Indirect(b, occlusion, envStrength);
    c += LZ_Direct(b, sun.direction, sun.color * (sun.distanceAttenuation * sun.shadowAttenuation));
#if defined(_ADDITIONAL_LIGHTS)
    uint count = uint(GetAdditionalLightsCount());
    for (uint i = 0u; i < count; i++)
    {
        half3 toLight, radiance;
        LZ_StreetLight(i, positionWS, toLight, radiance);
        c += LZ_Direct(b, toLight, radiance);
    }
#endif
    return c;
}

// ------------------------------------------------------------------ helpers
half3 LZ_ViewDir(float3 positionWS)
{
    return half3(normalize(_WorldSpaceCameraPos - positionWS));
}

half3 LZ_NormalFromMap(half4 packed, half scale, half3 normalWS, half4 tangentWS)
{
    half3 t = UnpackNormalScale(packed, scale);
    half3 bitangent = tangentWS.w * cross(normalWS, tangentWS.xyz);
    return normalize(tangentWS.xyz * t.x + bitangent * t.y + normalWS * t.z);
}

// for meshes without tangents: the frame follows from how the uv run over the surface
half3 LZ_NormalFromUV(half4 packed, half scale, float3 normalWS, float3 positionWS, float2 uv)
{
    half3 t = UnpackNormalScale(packed, scale);
    float3 px = ddx(positionWS), py = ddy(positionWS);
    float2 ux = ddx(uv), uy = ddy(uv);
    float3 a = cross(py, normalWS), b = cross(normalWS, px);
    float side = dot(px, a) < 0.0 ? -1.0 : 1.0;
    float3 tangent = a * ux.x + b * uy.x, bitangent = a * ux.y + b * uy.y;
    float inv = side * rsqrt(max(max(dot(tangent, tangent), dot(bitangent, bitangent)), 1e-20));
    return half3(normalize(tangent * (inv * t.x) + bitangent * (inv * t.y) + normalWS * t.z));
}

half4 LZ_TangentWS(float4 tangentOS)
{
    return half4(TransformObjectToWorldDir(tangentOS.xyz), tangentOS.w * GetOddNegativeScale());
}

// A coat hides what is worn under it even where a moving leg comes a little through the cloth:
// its depth is moved towards the camera, its place on the screen stays the same.
float4 LZ_LeadHClip(float3 positionWS, float metres)
{
    float4 p = TransformWorldToHClip(positionWS);
    float3 v = _WorldSpaceCameraPos.xyz - positionWS;
    float4 q = TransformWorldToHClip(positionWS + v * (metres / max(length(v), 0.1)));
    p.z = q.z / q.w * p.w;
    return p;
}

// camera facing sprite: corner = xy (-.5 .. +.5), z = size in metres, w = rotation in radians
float4 LZ_SpriteToHClip(float3 centerOS, float4 corner)
{
    float3 view = TransformWorldToView(TransformObjectToWorld(centerOS));
    float s, c;
    sincos(corner.w, s, c);
    float size = corner.z * min(1.0, max(-view.z, 0.0) / 0.3);          // never fills the screen
    view.xy += float2(corner.x * c - corner.y * s, corner.x * s + corner.y * c) * size;
    return TransformWViewToHClip(view);
}

// radial falloff of the original glow sprite: 1 at the centre, .55 at .18, .14 at .45, 0 at 1
half LZ_Glow(float2 uv)
{
    half r = half(length(uv * 2.0 - 1.0));
    half a = lerp(1.0, 0.55, saturate(r / 0.18));
    a = lerp(a, 0.14, saturate((r - 0.18) / 0.27));
    return lerp(a, 0.0, saturate((r - 0.45) / 0.55));
}

half LZ_NightFactor(half nightEmission)
{
    return lerp(1.0, half(_LZ_Emis), nightEmission);
}

#endif
