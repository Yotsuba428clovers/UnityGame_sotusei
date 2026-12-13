Shader "Sotusei/Stormcourt Afterglow"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Cloud panorama (HDR)", 2D) = "gray" {}
        _Sky ("Overhead", Color) = (0.115,0.153,0.32,1)
        _Horizon ("Mist", Color) = (0.345,0.512,0.66,1)
        _Sunset ("Break in the clouds", Color) = (0.96,0.59,0.41,1)
        _Radius ("Corona radius", Range(0.018,0.12)) = 0.064
        _Elevation ("Sun elevation", Range(0.01,0.45)) = 0.069
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            half4 _MainTex_HDR;
            half4 _Sky, _Horizon, _Sunset;
            float _Radius, _Elevation;

            struct Varyings { float4 pos:SV_POSITION; float3 ray:TEXCOORD0; };
            Varyings vert(float4 vertex:POSITION)
            {
                Varyings o;
                o.pos = UnityObjectToClipPos(vertex);
                o.ray = vertex.xyz;
                return o;
            }

            float hash(float2 p)
            {
                float3 h = frac(p.xyx * float3(.1031,.11369,.13787));
                h += dot(h, h.yzx + 19.19);
                return frac((h.x + h.y) * h.z);
            }

            float noise(float2 p)
            {
                float2 i = floor(p), w = frac(p);
                w = w*w*(3.0-2.0*w);
                float a = lerp(hash(i),hash(i+float2(1,0)),w.x);
                float b = lerp(hash(i+float2(0,1)),hash(i+1),w.x);
                return lerp(a,b,w.y);
            }

            // One opaque sky pass. The existing panorama supplies high-altitude
            // values; the wind-swept cloud shelf masks the northwest corona.
            half4 frag(Varyings i):SV_Target
            {
                float3 d = normalize(i.ray);
                float2 uv = float2(1.01-atan2(d.z,d.x)*0.15915494,
                                   .55+asin(clamp(d.y,-1.0,1.0))*.31830989);
                half3 cloud = DecodeHDR(tex2D(_MainTex,uv), _MainTex_HDR);
                half light = saturate(dot(cloud,half3(.24,.65,.11)) * .8);
                float elev = max(d.y,0);
                float3 sun = normalize(float3(-.355,_Elevation,1));
                float dist = length(d-sun);
                half gleam = exp2(-dist * 4.45);
                half mist = exp2(-elev*5.4);
                half3 sky = lerp(_Sky.rgb,_Horizon.rgb,mist);
                sky = lerp(sky, _Sunset.rgb, gleam*mist);
                sky += half3(.15,.18,.23)*light*(1.0-mist*.62);
                half rimDistance = abs(dist-_Radius);
                half corona = exp2(-rimDistance*155.0);
                half eclipse = 1.0-smoothstep(_Radius-.003,_Radius,dist);
                sky = lerp(sky,lerp(_Sky.rgb,_Sunset.rgb,.19),eclipse*.83);
                sky += _Sunset.rgb * (exp2(-rimDistance*25.0)*.56 + corona*.74);
                sky += half3(1,.75,.38) * (1.0-smoothstep(.001,.004,rimDistance));

                float2 p = float2(d.x - .33*d.z, d.y + .031*d.z)*float2(4.8,27);
                p += float2(_Time.y*.009,6.21);
                p.y += .15*noise(p*float2(3.3,.64));
                half n = .53*noise(p) + .255*noise(p*2.19+13.3)
                       + .14*noise(p*5.25) + .075*noise(p*11.3);
                half shelf = n + smoothstep(.015,.31,elev)*.31 - gleam*.09;
                half shade = smoothstep(.54,.673,shelf)*smoothstep(.0,.04,elev);
                half3 cloudColor = lerp(_Sky.rgb,_Horizon.rgb,.106 + .09*light + .14*(1.0-n));
                half rim = smoothstep(.456,.54,shelf)*(1-smoothstep(.54,.67,shelf));
                sky = lerp(sky,cloudColor,shade*.86);
                sky += _Sunset.rgb*rim*.36*gleam;
                sky = lerp(_Sky.rgb,sky,smoothstep(-.45,-.01,d.y));
                return half4(sky,1);
            }
            ENDCG
        }
    }
    Fallback Off
}
