Shader "Custom/AnimeVfxMesh"
{
    Properties
    {
        _BaseMap ("Base Texture", 2D) = "white" {}
        _BaseColor ("Base Tint & Alpha", Color) = (1, 1, 1, 1)
        _RimColor ("Fresnel Rim Glow", Color) = (1, 1, 1, 1)
        _RimPower ("Rim Power", Range(0.5, 8.0)) = 2.2
        _RimStrength ("Rim Strength", Range(0.0, 4.0)) = 1.35
        _GlowBoost ("Glow Boost", Range(0.5, 3.5)) = 1.30
        _TintMix ("Element Tint Mix", Range(0.0, 1.0)) = 0.15
        _PulseSpeed ("Energy Pulse Speed", Range(0.0, 14.0)) = 4.5
        _PulseAmp ("Energy Pulse Amp", Range(0.0, 0.45)) = 0.12
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+5"
        }

        // Pass 1: Depth Pre-Pass to prevent self-sorting glitches on complex 3D sculpted VFX meshes
        Pass
        {
            Name "VfxDepthPrepass"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            ColorMask 0
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex vertDepth
            #pragma fragment fragDepth
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _RimColor;
                half _RimPower;
                half _RimStrength;
                half _GlowBoost;
                half _TintMix;
                half _PulseSpeed;
                half _PulseAmp;
            CBUFFER_END

            struct DepthIn
            {
                float4 positionOS : POSITION;
            };

            struct DepthOut
            {
                float4 positionCS : SV_POSITION;
            };

            DepthOut vertDepth(DepthIn v)
            {
                DepthOut o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                return o;
            }

            half4 fragDepth(DepthOut i) : SV_Target
            {
                clip(_BaseColor.a - 0.04);
                return 0;
            }
            ENDHLSL
        }

        // Pass 2: Stylized Anime Emissive + Fresnel Rim + Smooth Alpha
        Pass
        {
            Name "AnimeVfxForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _RimColor;
                half _RimPower;
                half _RimStrength;
                half _GlowBoost;
                half _TintMix;
                half _PulseSpeed;
                half _PulseAmp;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float3 viewDirWS  : TEXCOORD2;
                float3 posOS      : TEXCOORD3;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs posInputs = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = posInputs.positionCS;
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.viewDirWS = GetWorldSpaceNormalizeViewDir(posInputs.positionWS);
                o.posOS = v.positionOS.xyz;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                half luma = dot(tex.rgb, half3(0.299, 0.587, 0.114));

                // Preserve hand-painted detail while allowing clean element-color harmonization
                half3 tintedTex = lerp(tex.rgb * _BaseColor.rgb, _BaseColor.rgb * (0.42 + luma * 1.15), _TintMix);

                // Subtle cel-shaded form contrast from top-front directional light so 3D sculpture reads vividly
                half3 n = normalize(i.normalWS);
                half3 v = normalize(i.viewDirWS);
                half ndotl = saturate(dot(n, normalize(half3(0.35, 0.85, 0.40))) * 0.5 + 0.5);
                half celShade = lerp(0.76, 1.16, smoothstep(0.32, 0.68, ndotl));

                // Luminous anime Fresnel rim glow (Genshin / HSR crystal & energy edge look)
                half fresnel = pow(1.0 - saturate(dot(n, v)), _RimPower);
                half pulse = 1.0 + sin(_Time.y * _PulseSpeed + i.posOS.y * 2.5) * _PulseAmp;

                half3 col = tintedTex * celShade * _GlowBoost * pulse + _RimColor.rgb * (fresnel * _RimStrength * pulse);

                // Slight alpha boost on Fresnel rim for crystalline/energy silhouette feel
                half alpha = saturate(_BaseColor.a * (0.86 + fresnel * 0.25));
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Unlit"
}
