// Car windows, spectacle lenses: tinted, with full strength reflections. Alpha of the colour = opacity.
Shader "LazZiya/Glass"
{
    Properties
    {
        [MainColor] _BaseColor("Color, alpha = opacity", Color) = (0.04, 0.06, 0.07, 0.62)
        _Smoothness("Smoothness", Range(0, 1)) = 0.95
        _EnvIntensity("Reflection strength", Range(0, 3)) = 1.2
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_instancing
            #include "LZCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Smoothness;
                half _EnvIntensity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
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
                return o;
            }

            half4 Fragment(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half3 v = LZ_ViewDir(i.positionWS);
                float3 n = normalize(i.normalWS);
                n *= dot(n, float3(v)) < 0.0 ? -1.0 : 1.0;      // a pane has no inside: always lit from the side it is seen
                LZSurface s;
                s.albedo = _BaseColor.rgb * _BaseColor.a;       // premultiplied: only the tint fades, reflections stay
                s.metallic = 0.0;
                s.roughness = 1.0 - _Smoothness;
                s.occlusion = 1.0;
                s.normalWS = half3(n);
                s.env = _EnvIntensity;
                LZBrdf b = LZ_MakeBrdf(s, v, LZ_GeometricRoughness(n));
                half3 c = LZ_Lighting(b, 1.0, s.env, i.positionWS);
                half f = 1.0 - b.nv;
                half alpha = saturate(_BaseColor.a + (1.0 - _BaseColor.a) * (f * f * f * f));
                half fog = LZ_FogVisibility(i.positionWS);
                return half4(c * fog + unity_FogColor.rgb * (alpha * (1.0 - fog)), alpha);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
