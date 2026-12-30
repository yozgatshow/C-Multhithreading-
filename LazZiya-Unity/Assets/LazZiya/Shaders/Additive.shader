// Added light: bullet tracers, flashes, lamp halos and the warm pools under street lamps.
// _Shape 0 = ribbon (soft across uv.x), 1 = round glow. _Billboard 1 = sprite as in Particle: uv0 = corner, size, rotation.
// Brightness = alpha of _BaseColor * _Opacity.
Shader "LazZiya/Additive"
{
    Properties
    {
        [MainColor] _BaseColor("Color", Color) = (1, 0.76, 0.48, 1)
        _Opacity("Brightness", Float) = 1
        [Enum(Ribbon, 0, Glow, 1)] _Shape("Shape", Float) = 1
        [ToggleUI] _Billboard("Face the camera", Float) = 0
        _Offset("Depth offset", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }

        Pass
        {
            Name "Effect"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One, Zero One
            ZWrite Off
            Cull Off
            Offset [_Offset], [_Offset]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "LZCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _Opacity;
                float _Shape;
                float _Billboard;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                half3  color      : TEXCOORD1;
            };

            Varyings Vertex(Attributes v)
            {
                Varyings o = (Varyings)0;
                bool sprite = _Billboard > 0.5;
                o.positionCS = sprite ? LZ_SpriteToHClip(v.positionOS.xyz, v.uv) : TransformObjectToHClip(v.positionOS.xyz);
                o.uv = sprite ? v.uv.xy + 0.5 : v.uv.xy;
                half fog = LZ_FogVisibility(TransformObjectToWorld(v.positionOS.xyz));
                half3 tint = _Shape > 0.5 ? half3(1.0, 1.0, 1.0) : v.color.rgb;     // only ribbons carry vertex colours
                o.color = _BaseColor.rgb * tint * (_BaseColor.a * _Opacity * fog);
                return o;
            }

            half4 Fragment(Varyings i) : SV_Target
            {
                half x = half(1.0 - abs(i.uv.x * 2.0 - 1.0));
                half a = _Shape > 0.5 ? LZ_Glow(i.uv) : x * x * (3.0 - 2.0 * x);
                return half4(i.color * a, 0.0);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
