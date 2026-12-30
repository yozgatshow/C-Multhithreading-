// Eyeball: painted iris and white under a wet, mirror-like cornea, shaded by the lids.
Shader "LazZiya/Eye"
{
    Properties
    {
        [MainTexture] _BaseMap("Color map", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1, 1, 1, 1)
        [Normal] _BumpMap("Normal map (iris)", 2D) = "bump" {}
        _BumpScale("Normal strength", Range(0, 2)) = 1
        _Smoothness("Cornea smoothness", Range(0, 1)) = 0.94
        _LidShade("Shade under the upper lid", Range(0, 1)) = 0.45
        _EnvIntensity("Reflection strength", Range(0, 3)) = 1.2
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Cull [_Cull]

        HLSLINCLUDE
        #include "LZCommon.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _BumpScale;
            half _Smoothness;
            half _LidShade;
            half _EnvIntensity;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                half4  tangentWS  : TEXCOORD2;
                float2 uv         : TEXCOORD3;
            };

            Varyings Vertex(Attributes v)
            {
                Varyings o = (Varyings)0;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.tangentWS = LZ_TangentWS(v.tangentOS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }

            // the painted eye follows the iris normal, the highlight follows the smooth cornea
            half3 EyeLight(LZBrdf cornea, half3 iris, half3 albedo, half3 l, half3 radiance)
            {
                half nl = saturate(dot(cornea.n, l));
                half3 under = albedo * saturate(dot(iris, l) * 0.8 + 0.2);
                return radiance * (under + LZ_Specular(cornea, l, nl) * nl);
            }

            half4 Fragment(Varyings i) : SV_Target
            {
                half3 ng = half3(normalize(i.normalWS));
                half3 iris = LZ_NormalFromMap(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale, ng, i.tangentWS);
                half shade = 1.0 - _LidShade * smoothstep(-0.15, 0.75, ng.y);
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb * shade;

                LZSurface s;
                s.albedo = half3(0.0, 0.0, 0.0);
                s.metallic = 0.0;
                s.roughness = 1.0 - _Smoothness;
                s.occlusion = shade;
                s.normalWS = ng;
                s.env = _EnvIntensity;
                LZBrdf b = LZ_MakeBrdf(s, LZ_ViewDir(i.positionWS), 0.0);

                Light sun = LZ_MainLight(i.positionWS);
                half3 c = LZ_Indirect(b, shade, s.env) + albedo * (LZ_Hemisphere(iris) + LZ_EnvDiffuse(iris));
                c += EyeLight(b, iris, albedo, sun.direction, sun.color * (sun.distanceAttenuation * sun.shadowAttenuation));
#if defined(_ADDITIONAL_LIGHTS)
                uint count = uint(GetAdditionalLightsCount());
                for (uint k = 0u; k < count; k++)
                {
                    half3 toLight, radiance;
                    LZ_StreetLight(k, i.positionWS, toLight, radiance);
                    c += EyeLight(b, iris, albedo, toLight, radiance);
                }
#endif
                return half4(LZ_Fog(c, i.positionWS), 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex LZ_ShadowVertex
            #pragma fragment LZ_ShadowFragment
            #include "LZPasses.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex LZ_DepthVertex
            #pragma fragment LZ_DepthFragment
            #include "LZPasses.hlsl"
            ENDHLSL
        }
    }

    FallBack Off
}
