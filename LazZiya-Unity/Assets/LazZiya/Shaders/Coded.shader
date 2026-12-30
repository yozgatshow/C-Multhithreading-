// Props, vehicles and stone work. The look sits in the vertex colours:
// rgb = square root of the linear colour, a = roughness and metal flag (below .5 metal: a / .49, else (a - .51) / .49).
// Alpha 1 means a plain linear colour; roughness and metal then come from the material.
Shader "LazZiya/Coded"
{
    Properties
    {
        [MainColor] _BaseColor("Color", Color) = (1, 1, 1, 1)
        _Roughness("Roughness (plain colours)", Range(0, 1)) = 0.92
        _Metallic("Metallic (plain colours)", Range(0, 1)) = 0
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
            half4 _BaseColor;
            half _Roughness;
            half _Metallic;
            half _EnvIntensity;
        CBUFFER_END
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
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                half4  color      : TEXCOORD2;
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
                o.color = v.color;
                return o;
            }

            half4 Fragment(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 n = normalize(i.normalWS) * IS_FRONT_VFACE(face, 1.0, -1.0);
                half a = i.color.a;
                bool plain = a > 0.996, metal = a < 0.5;
                LZSurface s;
                s.albedo = (plain ? i.color.rgb : i.color.rgb * i.color.rgb) * _BaseColor.rgb;
                s.metallic = plain ? _Metallic : metal ? 1.0 : 0.0;
                s.roughness = plain ? _Roughness : clamp(metal ? a / 0.49 : (a - 0.51) / 0.49, 0.06, 1.0);
                s.occlusion = 1.0;
                s.normalWS = half3(n);
                s.env = _EnvIntensity;
                LZBrdf b = LZ_MakeBrdf(s, LZ_ViewDir(i.positionWS), LZ_GeometricRoughness(n));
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
