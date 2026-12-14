Shader "Astell/Maya Toon"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Color (map1)", 2D) = "white" {}
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        _BaseGain("Maya base multiplier (linear)", Range(0,1)) = 0.7
        [Header(Illustration)]
        _PaintColor("Local paint (A = strength)", Color) = (1,1,1,0)
        _PaintRange("Paint mask: luma / warmth pairs", Vector) = (0.1,0.3,0.02,0.10)
        _PalePaint("Pale details (A = blue threshold)", Color) = (1,1,1,1)
        _HeroContrast("Inked shadow lift", Range(-2.5,1)) = 0.2
        _EdgeInk("Grazing edge ink", Range(0,0.6)) = 0.1
        [Header(Studio light)]
        _KeyInfluence("Arena key vs portrait fill", Range(0,1)) = 0.1
        _ShadeFeather("Cel transition", Range(0.005,0.2)) = 0.04
        _ShadowInk("Shadow tint", Color) = (0.83,0.88,1,1)
        _LitInk("Light tint", Color) = (1,0.98,0.96,1)
        [Header(Surface response)]
        _Lustre("Painted accent intensity", Range(0,0.6)) = 0.02
        _HighlightFloor("Light pigment threshold", Range(0,1)) = 0.52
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _ShadeSteps;
                half4 _ShadowInk;
                half4 _LitInk;
                half _KeyInfluence;
                half _ShadeFeather;
                half _Lustre;
                half _HighlightFloor;
                half4 _PaintColor;
                half4 _PaintRange;
                half4 _PalePaint;
                half _BaseGain;
                half _HeroContrast;
                half _EdgeInk;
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
                // Keep the authored map, including the eye paint and the current element.
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                half3 viewDir = SafeNormalize(-i.positionVS);
                #ifdef _ASTELL_GEOMETRIC_NORMALS
                    // Split hair normals flip at UV seams. Orient the strand plane toward
                    // the lens regardless of render-target orientation and face winding.
                    float3 planeNormal = SafeNormalize(cross(ddx(i.positionVS), ddy(i.positionVS)));
                    half3 n = dot(planeNormal, viewDir) < 0.0 ? -planeNormal : planeNormal;
                #else
                    half3 n = SafeNormalize(i.normalVS);
                    n = IS_FRONT_VFACE(face, n, -n);
                #endif
                Light key = GetMainLight();
                half3 sunVS = TransformWorldToViewDir(key.direction);
                half keyLevel = max(key.color.r, max(key.color.g, key.color.b));
                half influence = _KeyInfluence * saturate(keyLevel * key.distanceAttenuation);
                // A stable high front fill keeps the same broad painted shapes
                // as the actor turns. The stage key may move the terminator a little.
                half3 fill = half3(-0.19h, 0.71h, 0.68h);
                half diff = lerp(dot(n, fill), dot(n, sunVS), influence);
                half ramp = saturate(0.5h + 0.5h * diff);
                half w = max(_ShadeFeather, min(0.10h, fwidth(ramp) * 0.55h));
                half lightBand = smoothstep(_ShadeSteps.x - w, _ShadeSteps.x + w, ramp);
                half bounce = smoothstep(_ShadeSteps.y - w, _ShadeSteps.y + w, ramp);
                half shade = lerp(lerp(_ShadeSteps.w, _ShadeSteps.z, bounce), 1.0h, lightBand);
                // Pull only the selected pigments toward their local flat colour.
                // Warm skin/gold use both channels to protect the eyes, linework,
                // lips and elemental blues. Hair uses a neutral luminance mask.
                half luminance = dot(albedo, half3(.2126h, .7152h, .0722h));
                half warmth = min(albedo.r - albedo.b, 3.0h * (albedo.g - albedo.b));
                half mask = smoothstep(_PaintRange.x, _PaintRange.y, luminance)
                          * smoothstep(_PaintRange.z, _PaintRange.w, warmth);
                half3 paint = lerp(albedo, _PaintColor.rgb, _PaintColor.a * mask);
                // Bare fingers share the bracer atlas. Their warm paint contains
                // much more blue than the gold trim; keep those two inks apart.
                half pale = smoothstep(_PalePaint.a, _PalePaint.a + .15h, albedo.b);
                paint = lerp(paint, _PalePaint.rgb, .82h * mask * pale);
                half lift = 1.0h + 0.26h * _HeroContrast * (1.0h - smoothstep(.005h, .095h, luminance));
                half3 color = paint * (_BaseGain * shade * lift)
                            * lerp(_ShadowInk.rgb, _LitInk.rgb, lightBand);

                // Highlights belong to the painted texels, not a moving half-vector.
                // No light rim or extruded outline, just a thin dark edge at grazing angles.
                half accent = smoothstep(_HighlightFloor, _HighlightFloor + 0.035h, luminance);
                color *= 1.0h + accent * _Lustre;
                half edge = 1.0h - smoothstep(0.035h, 0.16h, abs(dot(n, viewDir)));
                color *= 1.0h - edge * _EdgeInk;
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
