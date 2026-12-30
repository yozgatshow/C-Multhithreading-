// Plain lit surface with optional colour and glow maps: signs, boards, lamps, car lights, dark glass.
Shader "LazZiya/Lit"
{
    Properties
    {
        [MainTexture] _BaseMap("Color map", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1, 1, 1, 1)
        _Roughness("Roughness", Range(0, 1)) = 0.6
        _Metallic("Metallic", Range(0, 1)) = 0
        [NoScaleOffset] _EmissionMap("Glow map", 2D) = "white" {}
        _EmissionColor("Glow color", Color) = (0, 0, 0, 1)
        _EmissionStrength("Glow strength", Float) = 1
        _NightEmission("Glow only at night", Range(0, 1)) = 0
        _EnvIntensity("Reflection strength", Range(0, 3)) = 1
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
            half4 _EmissionColor;
            half _EmissionStrength;
            half _NightEmission;
            half _Roughness;
            half _Metallic;
            half _EnvIntensity;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_EmissionMap);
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
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vertex(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }

            half4 Fragment(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 n = normalize(i.normalWS) * IS_FRONT_VFACE(face, 1.0, -1.0);
                LZSurface s;
                s.albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                s.metallic = _Metallic;
                s.roughness = _Roughness;
                s.occlusion = 1.0;
                s.normalWS = half3(n);
                s.env = _EnvIntensity;
                LZBrdf b = LZ_MakeBrdf(s, LZ_ViewDir(i.positionWS), LZ_GeometricRoughness(n));
                half3 c = LZ_Lighting(b, s.occlusion, s.env, i.positionWS);
                c += SAMPLE_TEXTURE2D(_EmissionMap, sampler_BaseMap, i.uv).rgb * _EmissionColor.rgb * (_EmissionStrength * LZ_NightFactor(_NightEmission));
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
            #pragma multi_compile_instancing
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
            #pragma multi_compile_instancing
            #include "LZPasses.hlsl"
            ENDHLSL
        }
    }

    FallBack Off
}
