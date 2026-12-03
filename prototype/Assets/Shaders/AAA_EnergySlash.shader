Shader "Custom/AAA_EnergySlash"
{
    Properties
    {
        _CoreColor ("Core Color (HDR)", Color) = (1, 1, 1, 1)
        _EdgeColor ("Edge Color (HDR)", Color) = (0.4, 0.85, 1, 1)
        _Glow ("Glow Intensity", Range(0.5, 6.0)) = 2.2
        _Alpha ("Master Alpha", Range(0.0, 1.0)) = 0.85
        _Dissolve ("Dissolve Progress", Range(0.0, 1.0)) = 0.0
        _NoiseScale ("Noise Scale", Vector) = (4.0, 2.5, 0, 0)
        _ScrollSpeed ("Scroll Speed", Vector) = (1.6, 0.8, 0, 0)
        _FresnelPower ("Fresnel Power (0=Off)", Range(0.0, 6.0)) = 0.0
        _EdgeSoftness ("UV Edge Softness", Range(0.02, 0.5)) = 0.18
        _SrcBlend ("Src Blend", Float) = 5 // SrcAlpha
        _DstBlend ("Dst Blend", Float) = 1 // One (Additive)
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        LOD 100
        Cull Off
        ZWrite Off
        Blend [_SrcBlend] [_DstBlend]

        Pass
        {
            Name "AAA_EnergyForward"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float4 color       : COLOR;
                float3 normalWS    : TEXCOORD1;
                float3 viewDirWS   : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor;
                half4 _EdgeColor;
                half _Glow;
                half _Alpha;
                half _Dissolve;
                float4 _NoiseScale;
                float4 _ScrollSpeed;
                half _FresnelPower;
                half _EdgeSoftness;
            CBUFFER_END

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float valueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1.0, 0.0));
                float c = hash21(i + float2(0.0, 1.0));
                float d = hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float fbm(float2 p)
            {
                float v = 0.0;
                float amp = 0.55;
                for (int k = 0; k < 3; k++)
                {
                    v += valueNoise(p) * amp;
                    p = p * 2.07 + float2(13.1, 7.7);
                    amp *= 0.5;
                }
                return v;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);
                OUT.positionHCS = posInputs.positionCS;
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                OUT.normalWS = normInputs.normalWS;
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(posInputs.positionWS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float t = _Time.y;
                float2 uv = IN.uv;

                // 2層の流動FBMノイズでエネルギー筋・霧・揺らぎを生成
                float2 nUV1 = uv * _NoiseScale.xy + _ScrollSpeed.xy * t;
                float2 nUV2 = uv * (_NoiseScale.xy * 1.65) - _ScrollSpeed.xy * (t * 0.72);
                float n1 = fbm(nUV1);
                float n2 = fbm(nUV2 + float2(n1 * 0.6, n1 * 0.4));
                float flow = saturate(n1 * 0.58 + n2 * 0.52);

                // UV上下端のソフトマスク（板ポリ境界を完全に消す）
                float edgeY = smoothstep(0.0, _EdgeSoftness, uv.y) * smoothstep(1.0, 1.0 - _EdgeSoftness, uv.y);

                // フレネル（ドーム・霧球・風壁では正面が透けて敵が見え、輪郭が美しく発光）
                float fresnelMask = 1.0;
                if (_FresnelPower > 0.05)
                {
                    float ndotv = abs(dot(normalize(IN.normalWS), normalize(IN.viewDirWS)));
                    float rim = pow(saturate(1.0 - ndotv), _FresnelPower);
                    fresnelMask = saturate(0.14 + rim * 1.15);
                }

                // ノイズ・エロージョン溶解（単純なフェードではなくエネルギー模様に沿って溶けて消える）
                float dissolveEdge = smoothstep(_Dissolve - 0.14, _Dissolve + 0.16, flow * edgeY * IN.color.a);
                float hotRim = smoothstep(_Dissolve - 0.04, _Dissolve + 0.10, flow * edgeY * IN.color.a) * (1.0 - dissolveEdge * 0.65);

                // コア白熱 → 属性カラーエッジへの2層グラデーション
                float coreWeight = saturate(pow(flow, 1.45) * 1.1 + hotRim * 0.55);
                half3 rgb = lerp(_EdgeColor.rgb, _CoreColor.rgb, coreWeight) * IN.color.rgb * _Glow;

                half finalAlpha = saturate(dissolveEdge * fresnelMask * edgeY * IN.color.a * _Alpha);
                if (finalAlpha < 0.004) discard;
                return half4(rgb, finalAlpha);
            }
            ENDHLSL
        }
    }
}
