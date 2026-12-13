Shader "Astell/Maya Toon"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Color (map1)", 2D) = "white" {}
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        _BaseGain("Maya base multiplier (linear)", Range(0,1)) = 0.7
        _HeroContrast("Game contrast", Range(0,1)) = 0.85
        _ContourStrength("Silhouette light", Range(0,1)) = 0.15
        [HideInInspector] _BladeAxis("Blade Axis", Vector) = (0,0,0,0)
        [HideInInspector] _BladeGlow("Blade Glow", Vector) = (0,0,0,0)
        _ShadeSteps("Half Lambert thresholds / shade gains", Vector) = (0.5, 0.2, 0.5, 0.1)
        [Toggle(_ASTELL_GEOMETRIC_NORMALS)] _HairNormals("Use strand surface normals", Float) = 0
        [HideInInspector] _Cull("Cull", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Cull Off
        ZWrite On
        Pass
        {
            Name "AstellToon"
            Tags { "LightMode" = "UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma shader_feature_local_fragment _ASTELL_GEOMETRIC_NORMALS
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _ShadeSteps;
                half _BaseGain;
                half _HeroContrast;
                half _ContourStrength;
                float4 _BladeAxis;
                half4 _BladeGlow;
                half _Cull;
                half _HairNormals;
            CBUFFER_END
            struct Attributes { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 normalVS : TEXCOORD1; half fog : TEXCOORD2; float3 positionVS : TEXCOORD3; float bladeT : TEXCOORD4; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.vertex.xyz);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.normalVS = TransformWorldToViewDir(TransformObjectToWorldNormal(v.normal));
                o.positionVS = TransformWorldToView(TransformObjectToWorld(v.vertex.xyz));
                o.fog = ComputeFogFactor(o.positionCS.z);
                o.bladeT = dot(float4(TransformObjectToWorld(v.vertex.xyz), 1.0), _BladeAxis);
                return o;
            }
            half4 Frag(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                // The rig uses two-sided Toon with the viewport's implicit headlight.
                // The imported sRGB base map already contains the painted highlights.
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                #ifdef _ASTELL_GEOMETRIC_NORMALS
                    // The FBX's split hair normals flip across some UV seams.
                    // Recover the actual facing of each moving strand in view space.
                    float3 n = SafeNormalize(cross(ddx(i.positionVS), ddy(i.positionVS)));
                    half facing = IS_FRONT_VFACE(face, abs(n.z), -abs(n.z));
                    half3 rimNormal = IS_FRONT_VFACE(face, n, -n);
                #else
                    half3 rimNormal = SafeNormalize(i.normalVS);
                    half facing = rimNormal.z;
                #endif
                half halfLambert = saturate(0.5h + 0.5h * facing);
                half shade = halfLambert < _ShadeSteps.y ? _ShadeSteps.w :
                    (halfLambert < _ShadeSteps.x ? _ShadeSteps.z : 1.0h);
                half3 color = albedo * _BaseColor.rgb * (_BaseGain * shade);
                // Contrast in luminance keeps the authored elemental palette and skin hues.
                half luminance = dot(color, half3(.2126h,.7152h,.0722h));
                half gain = 0.86h + 0.36h * smoothstep(.06h, .63h, luminance);
                color *= lerp(1.0h, gain, _HeroContrast);
                // A narrow off-axis edge catches hair, shoulders and cloth, not the whole face.
                half edge = pow(saturate(1.0h - abs(facing)), 3.5h);
                half side = smoothstep(-.22h, .72h, -rimNormal.x + .42h * rimNormal.y);
                color += edge * side * _ContourStrength * half3(.58h,.72h,1.0h);
                half spark = saturate(1.0h - abs(i.bladeT - _BladeGlow.w) * 11.0h);
                color += _BladeGlow.rgb * smoothstep(0.12h, 0.26h, i.bladeT) * (0.35h + 0.65h * saturate(i.bladeT) + 1.6h * spark * spark);
                return half4(MixFog(color, i.fog), 1.0h);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}