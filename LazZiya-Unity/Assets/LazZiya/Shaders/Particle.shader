// Smoke, sparks, splashes, muzzle flash. Premultiplied: alpha 0 = pure light, alpha 1 = opaque smoke.
// All corners of a sprite sit at its centre; TEXCOORD0 = corner, size, rotation; TEXCOORD1 = colour and alpha, above 1 it glows.
Shader "LazZiya/Particle"
{
    Properties
    {
        _Brightness("Brightness", Range(0, 4)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }

        Pass
        {
            Name "Effect"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "LZCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Brightness;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 corner     : TEXCOORD0;
                float4 color      : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float4 color      : TEXCOORD1;
            };

            Varyings Vertex(Attributes v)
            {
                Varyings o = (Varyings)0;
                o.positionCS = LZ_SpriteToHClip(v.positionOS.xyz, v.corner);
                o.uv = v.corner.xy + 0.5;
                float a = max(v.color.a, 0.0);
                o.color = float4(v.color.rgb * (a * _Brightness), a > 1.0 ? 0.0 : a);
                return o;
            }

            half4 Fragment(Varyings i) : SV_Target
            {
                float a = LZ_Glow(i.uv);
                return half4(half3(i.color.rgb * a), half(i.color.a * a));
            }
            ENDHLSL
        }
    }

    FallBack Off
}
