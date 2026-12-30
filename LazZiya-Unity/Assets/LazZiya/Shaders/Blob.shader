// Soft contact shadow under people and cars.
Shader "LazZiya/Blob"
{
    Properties
    {
        [MainColor] _BaseColor("Color", Color) = (0, 0, 0, 1)
        _Opacity("Opacity", Range(0, 1)) = 0.72
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }

        Pass
        {
            Name "Effect"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            ZWrite Off
            Offset -2, -2

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_instancing
            #include "LZCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Opacity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                half   fog        : TEXCOORD1;
            };

            Varyings Vertex(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(positionWS);
                o.uv = v.uv;
                o.fog = LZ_FogVisibility(positionWS);
                return o;
            }

            half4 Fragment(Varyings i) : SV_Target
            {
                half r = half(length(i.uv * 2.0 - 1.0));
                half a = lerp(0.95, 0.6, saturate((r - 0.1) / 0.4));
                a = lerp(a, 0.0, saturate((r - 0.5) / 0.5));
                return half4(_BaseColor.rgb, a * _Opacity * i.fog);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
