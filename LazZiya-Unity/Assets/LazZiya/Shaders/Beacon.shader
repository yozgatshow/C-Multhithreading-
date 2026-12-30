// Red light column that marks a mission target: bright at the foot, fading upwards.
Shader "LazZiya/Beacon"
{
    Properties
    {
        [MainColor] _BaseColor("Color", Color) = (1, 0.349, 0.314, 1)
        _Opacity("Brightness", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+5" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }

        Pass
        {
            Name "Effect"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One, Zero One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "LZCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _Opacity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
            };

            Varyings Vertex(Attributes v)
            {
                Varyings o = (Varyings)0;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }

            half4 Fragment(Varyings i) : SV_Target
            {
                float a = pow(saturate(1.0 - i.uv.y), 2.2) * (0.30 + 0.08 * sin(_LZ_Time * 3.5)) * _Opacity;
                return half4(_BaseColor.rgb * half(a), 0.0);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
