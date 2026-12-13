Shader "YiXiYou/Obsidian Karma Mirror"
{
    Properties
    {
        _BaseColor ("Obsidian Mirror Core", Color) = (0.015, 0.036, 0.044, 1)
        _SwirlColor ("Spectral Yin-Mist Tint", Color) = (0.14, 0.46, 0.52, 1)
        _RimColor ("Ancient Bronze Rim", Color) = (0.20, 0.48, 0.48, 1)
        _BumpMap ("Hammered Bronze Micro-Bump", 2D) = "bump" {}
        _BumpScale ("Micro-Ripple", Range(0, 0.5)) = 0.08
        _SwirlStrength ("Yin-Mist Glow", Range(0, 1.5)) = 0.65
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 300
        Cull Off

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.5

        sampler2D _BumpMap;
        fixed4 _BaseColor, _SwirlColor, _RimColor;
        float _BumpScale, _SwirlStrength;

        struct Input
        {
            float2 uv_BumpMap;
            float3 worldPos;
            float3 viewDir;
            fixed facing : VFACE;
        };

        float hash21(float2 p)
        {
            p = frac(p * float2(127.1, 311.7));
            p += dot(p, p + 45.32);
            return frac(p.x * p.y);
        }

        float noise2(float2 p)
        {
            float2 i = floor(p), f = frac(p);
            f = f * f * (3.0 - 2.0 * f);
            float a = hash21(i), b = hash21(i + float2(1, 0));
            float c = hash21(i + float2(0, 1)), d = hash21(i + float2(1, 1));
            return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
        }

        float fbm(float2 p)
        {
            float v = 0.0, a = 0.5;
            for (int k = 0; k < 4; k++)
            {
                v += a * noise2(p);
                p = p * 2.03 + float2(13.7, 7.3);
                a *= 0.5;
            }
            return v;
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float3 n = UnpackScaleNormal(tex2D(_BumpMap, IN.uv_BumpMap * 1.5), _BumpScale);
            if (IN.facing < 0) n.z = -n.z;
            o.Normal = normalize(n);

            // Slowly drifting domain-warped spectral yin-mist inside the obsidian mirror
            float2 p = IN.worldPos.xy * 0.95 + IN.worldPos.z * 0.35;
            float t = _Time.y * 0.12;
            float2 warp = float2(fbm(p + float2(t, -t * 0.6)), fbm(p + float2(-t * 0.7, t * 0.8) + 4.2));
            float swirl = fbm(p * 1.4 + warp * 2.1);
            float wisps = smoothstep(0.50, 0.76, swirl);

            float ndv = saturate(dot(o.Normal, normalize(IN.viewDir)));
            float fresnel = pow(1.0 - ndv, 3.0);

            o.Albedo = lerp(_BaseColor.rgb, _SwirlColor.rgb * 0.35, wisps);
            o.Metallic = 0.94;
            o.Smoothness = 0.93;
            o.Emission = _SwirlColor.rgb * wisps * _SwirlStrength + _RimColor.rgb * fresnel * 0.22;
        }
        ENDCG
    }
    Fallback "Standard"
}
