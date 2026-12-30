// People: skin with soft red light bleeding, cloth with fine weave and sheen, leather and metal from one set of maps.
// _MaskMap: R metallic, G occlusion, B cloth, A smoothness. B: 0 = skin, leather, metal; .5 = cloth; 1 = wool that takes _ClothTint.
Shader "LazZiya/Character"
{
    Properties
    {
        [MainTexture] _BaseMap("Color map", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1, 1, 1, 1)
        [Normal] _BumpMap("Normal map", 2D) = "bump" {}
        _BumpScale("Normal strength", Range(0, 2)) = 1
        [NoScaleOffset] _MaskMap("Metallic, occlusion, cloth, smoothness", 2D) = "white" {}
        _Metallic("Metallic", Range(0, 1)) = 0
        _Smoothness("Smoothness", Range(0, 1)) = 1
        _OcclusionStrength("Occlusion strength", Range(0, 1)) = 1
        [Normal] [NoScaleOffset] _DetailNormal("Detail normal (weave, pores)", 2D) = "bump" {}
        _DetailTiling("Detail tiling", Float) = 24
        _DetailStrength("Detail strength", Range(0, 2)) = 0
        _ClothTint("Cloth tint", Color) = (1, 1, 1, 1)
        _SheenColor("Cloth sheen", Color) = (0.12, 0.12, 0.13, 1)
        _SheenPower("Sheen falloff", Range(1, 10)) = 4
        _Subsurface("Skin softness", Range(0, 1)) = 0
        _SubsurfaceColor("Skin bleed color", Color) = (1, 0.35, 0.2, 1)
        _RimStrength("Rim light", Range(0, 3)) = 1
        _EnvIntensity("Reflection strength", Range(0, 3)) = 1
        _EmissionColor("Glow color", Color) = (0, 0, 0, 1)
        _DepthLead("Coat drawn over what it covers, metres", Range(0, 0.06)) = 0.035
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
            half4 _ClothTint;
            half4 _SheenColor;
            half4 _SubsurfaceColor;
            half4 _EmissionColor;
            float _DetailTiling;
            half _DetailStrength;
            half _BumpScale;
            half _Metallic;
            half _Smoothness;
            half _OcclusionStrength;
            half _SheenPower;
            half _Subsurface;
            half _RimStrength;
            half _EnvIntensity;
            float _DepthLead;
        CBUFFER_END
        TEXTURE2D(_BaseMap);      SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap);      SAMPLER(sampler_BumpMap);
        TEXTURE2D(_MaskMap);
        TEXTURE2D(_DetailNormal); SAMPLER(sampler_DetailNormal);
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
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;      // r: 1 = no lead, 0 = full _DepthLead
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                half4  tangentWS  : TEXCOORD2;
                float2 uv         : TEXCOORD3;
            };

            Varyings Vertex(Attributes v)
            {
                Varyings o = (Varyings)0;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = LZ_LeadHClip(o.positionWS, _DepthLead * (1.0 - v.color.r));
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.tangentWS = LZ_TangentWS(v.tangentOS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }

            // light wraps around soft tissue, red further than green and blue
            half3 SkinLight(LZBrdf b, half3 soft, half skin, half3 l, half3 radiance)
            {
                half nl = dot(b.n, l);
                half w = 0.45 * skin;
                half wrapped = saturate((dot(soft, l) + w) / ((1.0 + w) * (1.0 + w)));
                half lit = saturate(nl);
                half3 amount = lerp(half3(lit, lit, lit), half3(wrapped, wrapped, wrapped), _SubsurfaceColor.rgb * skin);
                return radiance * (b.diffuse * amount + LZ_Specular(b, l, lit) * lit);
            }

            half4 Fragment(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                half4 mask = SAMPLE_TEXTURE2D(_MaskMap, sampler_BaseMap, i.uv);
                half cloth = mask.b;
                half skin = _Subsurface * saturate(1.0 - 2.0 * mask.b);
                half wet = half(_LZ_Wet);
                float3 ng = normalize(i.normalWS) * IS_FRONT_VFACE(face, 1.0, -1.0);
                half3 t = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale);
                half3 fine = UnpackNormalScale(SAMPLE_TEXTURE2D(_DetailNormal, sampler_DetailNormal, i.uv * _DetailTiling), _DetailStrength);
                t = normalize(half3(t.xy + fine.xy, t.z));
                half3 bitangent = half3(i.tangentWS.w * cross(i.normalWS, float3(i.tangentWS.xyz)));
                half3 n = normalize(i.tangentWS.xyz * t.x + bitangent * t.y + half3(ng) * t.z);

                LZSurface s;
                s.albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb * lerp(1.0, 0.8, wet * cloth);
                s.albedo *= lerp(half3(1.0, 1.0, 1.0), _ClothTint.rgb, saturate(mask.b * 2.0 - 1.0));
                s.metallic = mask.r * _Metallic;
                half rough = 1.0 - mask.a * _Smoothness;
                s.roughness = lerp(rough, rough * 0.72, wet);
                s.occlusion = lerp(1.0, mask.g, _OcclusionStrength);
                s.normalWS = n;
                s.env = _EnvIntensity;
                half3 v = LZ_ViewDir(i.positionWS);
                LZBrdf b = LZ_MakeBrdf(s, v, LZ_GeometricRoughness(ng));
                b.specular = lerp(b.specular, b.specular * 0.6, cloth * (1.0 - s.metallic));
                half3 soft = normalize(lerp(n, half3(ng), 0.6));

                Light sun = LZ_MainLight(i.positionWS);
                half3 sunLight = sun.color * (sun.distanceAttenuation * sun.shadowAttenuation);
                half3 c = LZ_Indirect(b, s.occlusion, s.env);
                c += SkinLight(b, soft, skin, sun.direction, sunLight);
                half3 around = LZ_Hemisphere(n) + sunLight * (0.5 + 0.5 * dot(n, sun.direction));
#if defined(_ADDITIONAL_LIGHTS)
                uint count = uint(GetAdditionalLightsCount());
                for (uint k = 0u; k < count; k++)
                {
                    half3 toLight, radiance;
                    LZ_StreetLight(k, i.positionWS, toLight, radiance);
                    c += SkinLight(b, soft, skin, toLight, radiance);
                    around += radiance * saturate(0.5 + 0.5 * dot(n, toLight));
                }
#endif
                // short fibres catch light at grazing angles
                half f = saturate(1.0 - b.nv);
                c += _SheenColor.rgb * around * (cloth * s.occlusion * pow(f, _SheenPower));
                // cool edge light from the sky that separates people from the dark street
                half upView = max(TransformWorldToViewDir(float3(n)).y, 0.0);
                c += half3(0.085, 0.095, 0.115) * (_RimStrength * s.occlusion * pow(f, 3.2) * (0.35 + 0.65 * upView)) * (0.6 + 3.0 * s.albedo);
                c += _EmissionColor.rgb;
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
            #define LZ_DEPTH_LEAD _DepthLead
            #include "LZPasses.hlsl"
            ENDHLSL
        }
    }

    FallBack Off
}
