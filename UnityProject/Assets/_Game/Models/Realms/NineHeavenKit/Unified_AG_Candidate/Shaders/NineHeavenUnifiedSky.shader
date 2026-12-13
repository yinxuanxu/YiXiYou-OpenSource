Shader "Zaomeng/NineHeaven/Unified Sky"
{
    Properties
    {
        _ZenithColor ("Zenith Color", Color) = (0.24, 0.38, 0.56, 1)
        _HorizonColor ("Horizon Color", Color) = (0.76, 0.82, 0.88, 1)
        _LowerMistColor ("Lower Mist Color", Color) = (0.68, 0.74, 0.80, 1)
        _SunColor ("Sun Color", Color) = (1.0, 0.92, 0.76, 1)
        _SunDir ("Sun Direction", Vector) = (-0.42, 0.36, 0.83, 0)
        _SunSize ("Sun Disc Size", Range(0.005, 0.08)) = 0.025
        _SunGlow ("Sun Glow Strength", Range(0, 2.5)) = 0.85
        _CloudColor ("Cloud Lit Color", Color) = (0.95, 0.95, 0.93, 1)
        _CloudShadowColor ("Cloud Shadow Color", Color) = (0.45, 0.52, 0.60, 1)
        _CloudCoverage ("Cloud Coverage", Range(-0.25, 0.55)) = 0.12
        _CloudSpeed ("Cloud Drift Speed", Range(0, 0.08)) = 0.012
        _Exposure ("Exposure", Range(0.4, 1.8)) = 1.05
        _LightningFlash ("Lightning Flash", Range(0, 1.5)) = 0.0
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            float4 _ZenithColor, _HorizonColor, _LowerMistColor;
            float4 _SunColor, _SunDir;
            float4 _CloudColor, _CloudShadowColor;
            float _SunSize, _SunGlow, _CloudCoverage, _CloudSpeed, _Exposure, _LightningFlash;

            struct AppData { float4 vertex : POSITION; };
            struct V2F { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };

            V2F Vert(AppData v)
            {
                V2F o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            float Hash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453123);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash(i);
                float b = Hash(i + float2(1.0, 0.0));
                float c = Hash(i + float2(0.0, 1.0));
                float d = Hash(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float Fbm(float2 p)
            {
                float v = 0.0;
                float a = 0.52;
                [unroll]
                for (int i = 0; i < 4; i++)
                {
                    v += a * Noise(p);
                    p = p * 2.07 + float2(11.3, 5.7);
                    a *= 0.48;
                }
                return v;
            }

            fixed4 Frag(V2F i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float3 sunDir = normalize(_SunDir.xyz);

                float up = saturate(d.y);
                float down = saturate(-d.y);
                float3 sky = lerp(_HorizonColor.rgb, _ZenithColor.rgb, pow(up, 0.55));
                sky = lerp(sky, _LowerMistColor.rgb, smoothstep(0.0, 0.35, down));

                // Mie scattering halo + crisp sun disc
                float sunCos = saturate(dot(d, sunDir));
                float halo = pow(sunCos, 6.0) * 0.38 + pow(sunCos, 36.0) * 0.65;
                float disc = smoothstep(1.0 - _SunSize * _SunSize * 0.5, 1.0 - _SunSize * _SunSize * 0.14, sunCos);
                sky += _SunColor.rgb * (halo * _SunGlow + disc * 1.65) * smoothstep(-0.08, 0.12, d.y);

                // Layered sky clouds with sun-facing silver/gold rim
                float horizonMask = smoothstep(0.02, 0.24, d.y);
                float2 uv = d.xz / max(0.16, d.y + 0.18) * 2.15 + float2(_Time.y * _CloudSpeed, _Time.y * _CloudSpeed * 0.35);
                float n1 = Fbm(uv);
                float n2 = Fbm(uv * 2.3 - float2(_Time.y * _CloudSpeed * 0.6, 3.1));
                float density = n1 * 0.72 + n2 * 0.28 + _CloudCoverage;
                float cloudMask = smoothstep(0.46, 0.76, density) * horizonMask;

                float sunRim = pow(sunCos, 5.0) * (1.0 - smoothstep(0.55, 0.92, density));
                float3 cloudLit = lerp(_CloudShadowColor.rgb, _CloudColor.rgb, smoothstep(0.45, 0.82, n1));
                cloudLit += _SunColor.rgb * sunRim * 0.55 * _SunGlow;

                // Optional T6 distant lightning glow inside storm clouds
                cloudLit += float3(0.75, 0.86, 1.0) * _LightningFlash * smoothstep(0.52, 0.82, n2);

                float3 col = lerp(sky, cloudLit, cloudMask * 0.92);
                col += float3(0.55, 0.68, 0.88) * _LightningFlash * 0.22 * horizonMask;
                return fixed4(col * _Exposure, 1.0);
            }
            ENDCG
        }
    }
}
