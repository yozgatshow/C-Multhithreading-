#ifndef LZ_PASSES_INCLUDED
#define LZ_PASSES_INCLUDED

// ShadowCaster and DepthOnly for every opaque "LazZiya/*" shader.
// Define LZ_ALPHATEST and LZ_AlphaTest(uv) before including to cut holes.

float3 _LightDirection;

struct LZDepthAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS   : NORMAL;
    float2 uv         : TEXCOORD0;
#if defined(LZ_DEPTH_LEAD)
    half4  color      : COLOR;
#endif
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct LZDepthVaryings
{
    float4 positionCS : SV_POSITION;
#if defined(LZ_ALPHATEST)
    float2 uv         : TEXCOORD0;
#endif
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

LZDepthVaryings LZ_ShadowVertex(LZDepthAttributes v)
{
    LZDepthVaryings o = (LZDepthVaryings)0;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_TRANSFER_INSTANCE_ID(v, o);
    float3 positionWS = TransformObjectToWorld(v.positionOS.xyz);
    float3 normalWS = TransformObjectToWorldNormal(v.normalOS);
    o.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection)));
#if defined(LZ_ALPHATEST)
    o.uv = v.uv;
#endif
    return o;
}

LZDepthVaryings LZ_DepthVertex(LZDepthAttributes v)
{
    LZDepthVaryings o = (LZDepthVaryings)0;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_TRANSFER_INSTANCE_ID(v, o);
#if defined(LZ_DEPTH_LEAD)
    o.positionCS = LZ_LeadHClip(TransformObjectToWorld(v.positionOS.xyz), LZ_DEPTH_LEAD * (1.0 - v.color.r));
#else
    o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
#endif
#if defined(LZ_ALPHATEST)
    o.uv = v.uv;
#endif
    return o;
}

half4 LZ_ShadowFragment(LZDepthVaryings i) : SV_Target
{
#if defined(LZ_ALPHATEST)
    LZ_AlphaTest(i.uv);
#endif
    return 0;
}

half LZ_DepthFragment(LZDepthVaryings i) : SV_Target
{
#if defined(LZ_ALPHATEST)
    LZ_AlphaTest(i.uv);
#endif
    return half(i.positionCS.z);
}

#endif
