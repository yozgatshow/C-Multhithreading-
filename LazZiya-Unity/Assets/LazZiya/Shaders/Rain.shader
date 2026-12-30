// Rain streaks. POSITION = random point in a 40 x 22 x 40 m box that wraps around the camera,
// TEXCOORD0 = (side 0 or 1, end -1 low or +1 high).
Shader "LazZiya/Rain"
{
    Properties
    {
        [MainColor] _BaseColor("Color", Color) = (0.87, 0.91, 0.96, 1)
        _Opacity("Opacity", Range(0, 1)) = 0.34
        _Width("Streak width (m)", Float) = 0.012
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+30" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }

        Pass
        {
            Name "Effect"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "LZCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Opacity;
                float _Width;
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
                const float3 box = float3(40.0, 22.0, 40.0);
                float3 p = v.positionOS.xyz;
                p.y -= _LZ_Time * 19.0;
                p.x -= _LZ_Time * 1.6;
                float3 q = p - _WorldSpaceCameraPos + box * 0.5;
                q = q - box * floor(q / box) - box * 0.5 + _WorldSpaceCameraPos;
                float across = v.uv.x > 0.5 ? 1.0 : -1.0, end = v.uv.y > 0.5 ? 1.0 : 0.0;
                float3 view = TransformWorldToView(q + float3(0.05, 0.62, 0.0) * end);
                float depth = max(-view.z, 0.05);
                // between one and three pixels wide, thinner ones get fainter instead
                float pixel = depth * 2.0 / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y);
                float width = clamp(_Width, pixel, pixel * 3.0);
                float3 dir = TransformWorldToViewDir(float3(0.05, 0.62, 0.0));
                float2 side = float2(dir.y, -dir.x) / max(length(dir.xy), 0.0001);
                view.xy += side * (across * 0.5 * width);
                o.positionCS = TransformWViewToHClip(view);
                float fade = (1.0 - smoothstep(8.0, 20.0, depth)) * (0.35 + 0.65 * end);
                o.uv = float2(across, fade * _Opacity * saturate(_Width / width * 1.6));
                return o;
            }

            half4 Fragment(Varyings i) : SV_Target
            {
                return half4(_BaseColor.rgb, half(i.uv.y * (1.0 - 0.6 * abs(i.uv.x))));
            }
            ENDHLSL
        }
    }

    FallBack Off
}
