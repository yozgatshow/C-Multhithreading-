// Hair, brows, moustache, lashes: cut-out strands with two shifted highlights. Strands run along V of the uv.
Shader "LazZiya/Hair"
{
    Properties
    {
        [MainTexture] _BaseMap("Color map, alpha = coverage", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1, 1, 1, 1)
        [Normal] _BumpMap("Normal map", 2D) = "bump" {}
        _BumpScale("Normal strength", Range(0, 2)) = 1
        _Cutoff("Cut-off", Range(0, 1)) = 0.4
        _SpecColor1("Upper highlight", Color) = (0.20, 0.19, 0.18, 1)
        _SpecColor2("Lower highlight", Color) = (0.16, 0.11, 0.07, 1)
        _SpecShift1("Upper shift", Range(-1, 1)) = 0.10
        _SpecShift2("Lower shift", Range(-1, 1)) = -0.08
        _SpecPower1("Upper sharpness", Range(4, 400)) = 140
        _SpecPower2("Lower sharpness", Range(4, 400)) = 34
        [ToggleUI] _AlphaToMask("Smooth edges with MSAA", Float) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Cull [_Cull]

        HLSLINCLUDE
        #include "LZCommon.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _SpecColor1;
            half4 _SpecColor2;
            half _BumpScale;
            half _Cutoff;
            half _SpecShift1;
            half _SpecShift2;
            half _SpecPower1;
            half _SpecPower2;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            AlphaToMask [_AlphaToMask]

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

            half Strand(float3 t, float3 h, half power)
            {
                float th = dot(t, h);
                return half(smoothstep(-1.0, 0.0, th) * pow(max(sqrt(saturate(1.0 - th * th)), 0.0001), float(power)));
            }

            half3 HairLight(half3 albedo, float3 n, float3 t1, float3 t2, float3 v, half3 l, half3 radiance, half wet)
            {
                float3 h = SafeNormalize(float3(l) + v);
                half nl = half(dot(n, float3(l)));
                half3 c = albedo * saturate(lerp(0.22, 1.0, nl));
                half3 spec = _SpecColor1.rgb * Strand(t1, h, _SpecPower1) + _SpecColor2.rgb * Strand(t2, h, _SpecPower2);
                return radiance * (c + spec * (saturate(nl * 1.6 + 0.25) * (1.0 + 0.8 * wet)));
            }

            half4 Fragment(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                half4 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor;
                half alpha = saturate((base.a - _Cutoff) / max(fwidth(base.a), 0.0001) + 0.5);
                clip(alpha - 0.02);

                half wet = half(_LZ_Wet);
                float3 ng = normalize(i.normalWS) * IS_FRONT_VFACE(face, 1.0, -1.0);
                half3 t = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale);
                float3 bitangent = normalize(i.tangentWS.w * cross(i.normalWS, float3(i.tangentWS.xyz)));
                float3 n = normalize(i.tangentWS.xyz * t.x + bitangent * t.y + ng * t.z);
                float shift = (dot(base.rgb, half3(0.3, 0.59, 0.11)) / max(dot(_BaseColor.rgb, half3(0.3, 0.59, 0.11)), 0.01) - 0.5) * 0.25;
                float3 t1 = normalize(bitangent + n * (_SpecShift1 + shift));
                float3 t2 = normalize(bitangent + n * (_SpecShift2 + shift));
                half3 v = LZ_ViewDir(i.positionWS);
                half3 albedo = base.rgb * lerp(1.0, 0.75, wet);

                Light sun = LZ_MainLight(i.positionWS);
                half3 c = albedo * (LZ_Hemisphere(half3(n)) + LZ_EnvDiffuse(half3(n)));
                half f = saturate(1.0 - dot(half3(n), v));
                half f2 = f * f;
                c += LZ_EnvDiffuse(reflect(-v, half3(n))) * _SpecColor1.rgb * (0.25 + 0.75 * f2 * f2 * f);
                c += HairLight(albedo, n, t1, t2, float3(v), sun.direction, sun.color * (sun.distanceAttenuation * sun.shadowAttenuation), wet);
#if defined(_ADDITIONAL_LIGHTS)
                uint count = uint(GetAdditionalLightsCount());
                for (uint k = 0u; k < count; k++)
                {
                    half3 toLight, radiance;
                    LZ_StreetLight(k, i.positionWS, toLight, radiance);
                    c += HairLight(albedo, n, t1, t2, float3(v), toLight, radiance, wet);
                }
#endif
                half upView = max(TransformWorldToViewDir(n).y, 0.0);
                c += half3(0.085, 0.095, 0.115) * (pow(f, 3.2) * (0.35 + 0.65 * upView)) * (0.6 + 3.0 * albedo);
                return half4(LZ_Fog(c, i.positionWS), alpha);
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
            #define LZ_ALPHATEST 1
            void LZ_AlphaTest(float2 uv)
            {
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, TRANSFORM_TEX(uv, _BaseMap)).a * _BaseColor.a - _Cutoff);
            }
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
            #define LZ_ALPHATEST 1
            void LZ_AlphaTest(float2 uv)
            {
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, TRANSFORM_TEX(uv, _BaseMap)).a * _BaseColor.a - _Cutoff);
            }
            #include "LZPasses.hlsl"
            ENDHLSL
        }
    }

    FallBack Off
}
