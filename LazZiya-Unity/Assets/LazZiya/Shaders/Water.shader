// Harbour water: two layers of moving waves over a dark, glossy surface.
Shader "LazZiya/Water"
{
    Properties
    {
        [MainColor] _BaseColor("Color", Color) = (0.047, 0.082, 0.094, 1)
        [Normal] _BumpMap("Waves", 2D) = "bump" {}
        _BumpScale("Wave strength", Range(0, 2)) = 0.5
        _Roughness("Roughness", Range(0, 1)) = 0.12
        _Speed("Drift (xy) and second layer (zw)", Vector) = (0.012, 0.02, -0.017, 0.011)
        _EnvIntensity("Reflection strength", Range(0, 3)) = 1.3
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        HLSLINCLUDE
        #include "LZCommon.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BumpMap_ST;
            float4 _Speed;
            half4 _BaseColor;
            half _BumpScale;
            half _Roughness;
            half _EnvIntensity;
        CBUFFER_END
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
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 uv         : TEXCOORD1;
            };

            Varyings Vertex(Attributes v)
            {
                Varyings o = (Varyings)0;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                float2 uv = TRANSFORM_TEX(v.uv, _BumpMap);
                o.uv = float4(uv + frac(_LZ_Time * _Speed.xy), uv * 2.7 + frac(_LZ_Time * _Speed.zw));
                return o;
            }

            half4 Fragment(Varyings i) : SV_Target
            {
                half3 a = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv.xy), _BumpScale * 0.86);
                half3 d = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv.zw), _BumpScale * 0.52);
                LZSurface s;
                s.albedo = _BaseColor.rgb;
                s.metallic = 0.0;
                s.roughness = _Roughness;
                s.occlusion = 1.0;
                // the plane is flat, its uv run along world x and z
                s.normalWS = normalize(half3(a.x + d.x, 1.0, a.y + d.y));
                s.env = _EnvIntensity;
                LZBrdf b = LZ_MakeBrdf(s, LZ_ViewDir(i.positionWS), LZ_GeometricRoughness(s.normalWS) * 0.15);
                half3 c = LZ_Lighting(b, s.occlusion, s.env, i.positionWS);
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
