// House fronts: colour, normal, roughness and lit window maps. Vertex colour = tint * .5.
Shader "LazZiya/Facade"
{
    Properties
    {
        [MainTexture] _BaseMap("Color map", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1, 1, 1, 1)
        _Brightness("Brightness", Range(0, 4)) = 1.75
        [Normal] _BumpMap("Normal map", 2D) = "bump" {}
        _BumpScale("Normal strength", Range(0, 2)) = 0.8
        [NoScaleOffset] _RoughnessMap("Roughness (G)", 2D) = "white" {}
        [NoScaleOffset] _EmissionMap("Lit windows", 2D) = "black" {}
        _EmissionDay("Windows by day", Range(0, 2)) = 0.05
        _EmissionNight("Windows at night", Range(0, 2)) = 0.62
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
            half _Brightness;
            half _BumpScale;
            half _EmissionDay;
            half _EmissionNight;
            half _EnvIntensity;
        CBUFFER_END
        TEXTURE2D(_BaseMap);      SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap);      SAMPLER(sampler_BumpMap);
        TEXTURE2D(_RoughnessMap);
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

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3  normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                half3  color      : TEXCOORD3;
            };

            Varyings Vertex(Attributes v)
            {
                Varyings o = (Varyings)0;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = half3(TransformObjectToWorldNormal(v.normalOS));
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.color = v.color.rgb * _BaseColor.rgb * _Brightness;
                return o;
            }

            half4 Fragment(Varyings i) : SV_Target
            {
                LZSurface s;
                s.albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * i.color;
                s.metallic = 0.0;
                s.roughness = SAMPLE_TEXTURE2D(_RoughnessMap, sampler_BaseMap, i.uv).g;
                s.occlusion = 1.0;
                // walls are upright: u runs along the wall, v straight up
                half3 n = normalize(i.normalWS);
                half3 t = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale);
                half3 along = n.y > 0.5 ? half3(1.0, 0.0, 0.0) : half3(-n.z, 0.0, n.x);
                s.normalWS = normalize(along * t.x + cross(along, n) * t.y + n * t.z);
                s.env = _EnvIntensity;
                LZBrdf b = LZ_MakeBrdf(s, LZ_ViewDir(i.positionWS), 0.0);
                half3 c = LZ_Lighting(b, s.occlusion, s.env, i.positionWS);
                c += SAMPLE_TEXTURE2D(_EmissionMap, sampler_BaseMap, i.uv).rgb * (_EmissionDay + _EmissionNight * half(_LZ_Emis));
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
