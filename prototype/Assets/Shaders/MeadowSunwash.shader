Shader "Sotusei/Meadow Sunwash"
{
    Properties
    {
        [NoScaleOffset] _MainTex("Meadow cloud panorama", 2D) = "white" {}
        _Tint("Cloud light", Color) = (1,0.94,0.83,1)
        _Exposure("Exposure", Range(0,2)) = 1
        _Rotation("Panorama rotation", Range(0,360)) = 0
        _Haze("Apricot horizon", Color) = (1,0.77,0.52,1)
        _Shade("Cloud shadow", Color) = (0.64,0.67,0.79,1)
        _Wash("Horizon reach", Range(0,1)) = 0.78
        _Gleam("Sunward glow", Range(0,1)) = 0.48
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint, _Haze, _Shade;
                half _Exposure, _Wash, _Gleam;
                float _Rotation;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float3 ray : TEXCOORD0; };
            Varyings Vert(float4 vertex : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(vertex.xyz);
                o.ray = vertex.xyz;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.ray);
                float2 uv = float2(0.5 - atan2(d.z, d.x) / TWO_PI + _Rotation / 360.0,
                                   0.5 + asin(clamp(d.y, -1.0, 1.0)) / PI);
                half3 pano = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).rgb;
                // Use the original hand-painted, blue-sky panorama as a value key.
                // Retain the painter's cloud breaks instead of tinting the whole image.
                half cloud = smoothstep(0.10h, 0.52h, pano.r);
                half silver = smoothstep(0.32h, 0.91h, pano.r);
                half horizon = (1.0h - smoothstep(0.0h, 0.68h, d.y)) * _Wash;
                half sun = saturate(dot(d, half3(-0.75h, 0.32h, -0.57h)));
                half warmth = smoothstep(0.22h, 1.0h, sun) * _Gleam;
                half3 glaze = lerp(_Shade.rgb, _Tint.rgb, silver);
                half3 cloudColor = glaze * (0.59h + 0.49h * pano.g);
                half3 air = lerp(pano, _Haze.rgb, horizon * 0.82h);
                half3 sky = lerp(air, cloudColor, cloud);
                sky += _Haze.rgb * warmth * (0.40h + 0.42h * silver);
                // The meadow's distant geometry ends in a cool linear fog bank.
                sky = lerp(unity_FogColor.rgb, sky, smoothstep(-0.08h, 0.11h, d.y));
                return half4(sky * _Exposure, 1.0h);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
