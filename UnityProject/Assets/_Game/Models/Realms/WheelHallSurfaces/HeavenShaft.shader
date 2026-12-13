Shader "YiXiYou/Heaven Shaft" {
    Properties {
        _Color("Shaft tint", Color) = (1.0,0.92,0.74,0.38)
        _Veil("Gate veil", Float) = 0
        _Power("Strength", Range(0,3)) = 1.55
        _EdgePower("Center focus", Range(0.2,4)) = 0.85
        _NoiseScale("Noise scale", Float) = 0.85
    }
    SubShader {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend One One
        ZWrite Off
        Cull Off
        Lighting Off

        Pass {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color;
            half _Veil, _Power, _EdgePower, _NoiseScale;
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; };
            struct v2f {
                float4 pos : SV_POSITION;
                float3 wpos : TEXCOORD0;
                float3 wnrm : TEXCOORD1;
                float3 lpos : TEXCOORD2;
            };

            v2f vert(appdata v) {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.wpos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.wnrm = UnityObjectToWorldNormal(v.normal);
                o.lpos = v.vertex.xyz;
                return o;
            }
            float hash(float2 p){ return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float noise(float2 p){
                float2 i = floor(p), f = frac(p); f = f*f*(3-2*f);
                return lerp(lerp(hash(i), hash(i+float2(1,0)), f.x),
                            lerp(hash(i+float2(0,1)), hash(i+float2(1,1)), f.x), f.y);
            }
            fixed4 frag(v2f i) : SV_Target {
                if (_Veil > 0.5) {
                    float r = length(i.lpos.xy * 2);
                    float fade = 1.0 - smoothstep(0.08, 0.98, r);
                    float dust = noise(i.lpos.xy * 6 + _Time.y * 0.025);
                    float a = fade * _Color.a * (0.72 + 0.28 * dust);
                    return fixed4(_Color.rgb * a, a);
                }
                float3 vd = normalize(_WorldSpaceCameraPos - i.wpos);
                // Soft center-bright, edge-faded volumetric beam (eliminates sharp cardboard edges)
                float facing = pow(saturate(abs(dot(normalize(i.wnrm), vd))), _EdgePower);

                // Smooth fade along shaft height (0..9.6m) and across tapered width
                float h = max(abs(i.lpos.y), abs(i.lpos.z));
                float h01 = saturate(h / 9.6);
                float vFade = smoothstep(0.0, 0.24, h01) * smoothstep(1.0, 0.58, h01);
                float halfW = lerp(3.1, 1.55, h01);
                float xFade = smoothstep(0.95, 0.10, abs(i.lpos.x) / max(halfW, 0.2));

                // Drifting dust mote streaks along the shaft
                float n = noise(float2(i.lpos.x * 1.4, h * 0.28) * _NoiseScale + float2(0.0, -_Time.y * 0.08)) * 0.62
                        + noise(float2(i.lpos.x * 3.8, h * 0.72) * _NoiseScale + float2(_Time.y * 0.04, _Time.y * 0.05)) * 0.38;

                float a = _Color.a * _Power * facing * vFade * xFade * (0.45 + 0.75 * n);
                return fixed4(_Color.rgb * a, a);
            }
            ENDCG
        }
    }
}
