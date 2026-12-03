Shader "Custom/AAA_HoloAfterimage"
{
    Properties
    {
        _RimColor ("Rim Color (HDR)", Color) = (0.85, 0.45, 1.0, 1.0)
        _CoreColor ("Core Color", Color) = (0.35, 0.12, 0.78, 1.0)
        _FresnelPower ("Fresnel Power", Range(1.0, 6.0)) = 2.4
        _Glow ("Glow Intensity", Range(0.5, 6.0)) = 2.4
        _Alpha ("Alpha", Range(0.0, 1.0)) = 0.85
        _Dissolve ("Dissolve", Range(0.0, 1.0)) = 0.0
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        LOD 100
        Cull Back
        ZWrite Off
        Blend SrcAlpha One

        Pass
        {
            Name "AAA_HoloAfterimageForward"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS  : TEXCOORD0;
                float3 normalWS    : TEXCOORD1;
                float3 viewDirWS   : TEXCOORD2;
                float localY       : TEXCOORD3;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _RimColor;
                half4 _CoreColor;
                half _FresnelPower;
                half _Glow;
                half _Alpha;
                half _Dissolve;
            CBUFFER_END

            float hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float noise3(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float n000 = hash31(i + float3(0,0,0));
                float n100 = hash31(i + float3(1,0,0));
                float n010 = hash31(i + float3(0,1,0));
                float n110 = hash31(i + float3(1,1,0));
                float n001 = hash31(i + float3(0,0,1));
                float n101 = hash31(i + float3(1,0,1));
                float n011 = hash31(i + float3(0,1,1));
                float n111 = hash31(i + float3(1,1,1));
                float nx00 = lerp(n000, n100, f.x);
                float nx10 = lerp(n010, n110, f.x);
                float nx01 = lerp(n001, n101, f.x);
                float nx11 = lerp(n011, n111, f.x);
                return lerp(lerp(nx00, nx10, f.y), lerp(nx01, nx11, f.y), f.z);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs pos = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs norm = GetVertexNormalInputs(IN.normalOS);
                OUT.positionHCS = pos.positionCS;
                OUT.positionWS = pos.positionWS;
                OUT.normalWS = norm.normalWS;
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(pos.positionWS);
                OUT.localY = IN.positionOS.y;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float ndotv = saturate(abs(dot(normalize(IN.normalWS), normalize(IN.viewDirWS))));
                float fresnel = pow(1.0 - ndotv, _FresnelPower);

                // 高速に走る細い走査線＆3Dエネルギーノイズ溶解
                float scan = 0.82 + 0.18 * sin(IN.positionWS.y * 42.0 - _Time.y * 18.0);
                float n = noise3(IN.positionWS * 4.5 + float3(0.0, -_Time.y * 2.4, 0.0));
                float heightBias = saturate(IN.localY * 0.45);
                float mask = smoothstep(_Dissolve - 0.15, _Dissolve + 0.18, n * 0.72 + heightBias * 0.38);

                half3 col = lerp(_CoreColor.rgb, _RimColor.rgb, saturate(fresnel * 1.35 + 0.15)) * _Glow * scan;
                half alpha = saturate((0.12 + fresnel * 0.92) * mask * _Alpha);
                if (alpha < 0.005) discard;
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
