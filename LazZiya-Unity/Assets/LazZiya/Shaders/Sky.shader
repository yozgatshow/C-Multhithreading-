// Sky dome: colour ramp, two layers of drifting cloud and the glow around the sun or moon. Colours come from the mood globals.
Shader "LazZiya/Sky"
{
    Properties
    {
    }

    SubShader
    {
        Tags { "RenderType" = "Background" "Queue" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Cull Off
            ZWrite Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "LZCommon.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dir        : TEXCOORD0;
            };

            Varyings Vertex(Attributes v)
            {
                Varyings o = (Varyings)0;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dir = v.positionOS.xyz;
                return o;
            }

            half4 Fragment(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float h = saturate(d.y);
                half3 c = lerp(_LZ_SkyHor.rgb, _LZ_SkyTop.rgb, half(pow(h + 0.00001, 0.55)));
                float2 q = float2(d.x, -d.z) / (h + 0.22);
                half n = SAMPLE_TEXTURE2D_LOD(_LZ_Noise, sampler_LZ_Noise, q * 0.09 + _LZ_Time * 0.0012, 0.0).r * 0.6
                       + SAMPLE_TEXTURE2D_LOD(_LZ_Noise, sampler_LZ_Noise, q * 0.23 - _LZ_Time * 0.0016, 0.0).g * 0.4;
                half k = smoothstep(0.36, 0.72, n) * half(_LZ_SkyDir.w) * half(smoothstep(0.0, 0.25, d.y));
                c = lerp(c, lerp(_LZ_SkyHor.rgb * 1.15, _LZ_SkyTop.rgb * 0.55, n), k);
                half g = half(max(dot(d, _LZ_SkyDir.xyz), 0.0));
                g *= g;
                c += _LZ_SkyGlow.rgb * (g * g * g * (1.0 - 0.5 * k));
                return half4(c, 1.0);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
