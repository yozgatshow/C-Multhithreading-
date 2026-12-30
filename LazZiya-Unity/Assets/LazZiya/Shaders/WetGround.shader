// Streets, pavements, quay and park: rain darkens and polishes them, puddles mirror the city (planar reflection).
Shader "LazZiya/WetGround"
{
    Properties
    {
        [MainTexture] _BaseMap("Color map", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1, 1, 1, 1)
        [Normal] _BumpMap("Normal map", 2D) = "bump" {}
        _BumpScale("Normal strength", Range(0, 2)) = 0.9
        _Puddle("Puddles", Range(0, 1)) = 1
        _EnvIntensity("Reflection strength", Range(0, 3)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        HLSLINCLUDE
        #include "LZCommon.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _BumpScale;
            half _Puddle;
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
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                float4 mirror     : TEXCOORD3;
            };

            Varyings Vertex(Attributes v)
            {
                Varyings o = (Varyings)0;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.mirror = mul(_LZ_ReflMatrix, float4(o.positionWS, 1.0));
                return o;
            }

            half4 Fragment(Varyings i) : SV_Target
            {
                const half3 up = half3(0.0, 1.0, 0.0);
                float2 xz = float2(i.positionWS.x, -i.positionWS.z);
                half wet = half(_LZ_Wet);
                half big = SAMPLE_TEXTURE2D(_LZ_Noise, sampler_LZ_Noise, xz * 0.0075).g;
                half nn = SAMPLE_TEXTURE2D(_LZ_Noise, sampler_LZ_Noise, xz * 0.021).r * 0.62
                        + SAMPLE_TEXTURE2D(_LZ_Noise, sampler_LZ_Noise, xz * 0.083).g * 0.38;
                half pud = smoothstep(0.505, 0.6, nn) * wet * _Puddle;

                LZSurface s;
                s.albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                s.albedo *= (0.78 + 0.5 * big) * lerp(1.0, 0.62, wet) * lerp(1.0, 0.62, pud);
                s.metallic = 0.0;
                s.roughness = lerp(lerp(0.93, 0.46, wet), 0.05, pud);
                s.occlusion = 1.0;
                half3 n = LZ_NormalFromUV(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale, normalize(i.normalWS), i.positionWS, i.uv);
                n = normalize(lerp(n, up, pud * 0.94));
                s.normalWS = n;
                s.env = _EnvIntensity;
                half3 v = LZ_ViewDir(i.positionWS);
                LZBrdf b = LZ_MakeBrdf(s, v, 0.0);
                half3 c = LZ_Lighting(b, s.occlusion, s.env, i.positionWS);

                UNITY_BRANCH
                if (_LZ_ReflOn > 0.5)
                {
                    half f = 1.0 - max(v.y, 0.0);
                    f *= f;
                    f *= f;
                    float2 r = i.mirror.xy / i.mirror.w + float2(n.x * 0.05, -n.z * 0.09);
                    half3 rc = SAMPLE_TEXTURE2D_LOD(_LZ_ReflTex, sampler_LZ_ReflTex, r, lerp(3.2, 0.4, pud)).rgb;
                    half k = lerp(0.10 + 0.34 * f, 0.16 + 0.84 * f, pud) * wet * _Puddle;
                    c = c * (1.0 - k * 0.6) + min(rc, 6.0) * k;
                }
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
