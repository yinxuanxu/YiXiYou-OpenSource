Shader "YiXiYou/Dark Glacial Ice"
{
    Properties
    {
        _DeepColor ("Deep Glacial Core", Color) = (0.025, 0.062, 0.105, 1)
        _EdgeColor ("Translucent Ice Edge", Color) = (0.36, 0.60, 0.80, 1)
        _CrackColor ("Internal Hairline Frost", Color) = (0.48, 0.64, 0.76, 1)
        _FrostColor ("Upward Rime Frost", Color) = (0.58, 0.68, 0.76, 1)
        _BumpMap ("Ice Micro Normal", 2D) = "bump" {}
        _Tiling ("Triplanar Tiling", Float) = 0.85
        _BumpScale ("Ice Relief", Range(0, 2.0)) = 0.65
        _FrostAmount ("Upward Frost Amount", Range(0, 1)) = 0.42
        _RimStrength ("Glacial Rim Sheen", Range(0, 0.8)) = 0.34
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 300

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.5

        sampler2D _BumpMap;
        fixed4 _DeepColor, _EdgeColor, _CrackColor, _FrostColor;
        float _Tiling, _BumpScale, _FrostAmount, _RimStrength;

        struct Input
        {
            float3 worldPos;
            float3 worldNormal;
            float3 viewDir;
            INTERNAL_DATA
        };

        float hash31(float3 p)
        {
            p = frac(p * 0.1031);
            p += dot(p, p.yzx + 33.33);
            return frac((p.x + p.y) * p.z);
        }

        float noise3(float3 p)
        {
            float3 i = floor(p), f = frac(p);
            f = f * f * (3.0 - 2.0 * f);
            float n000 = hash31(i + float3(0,0,0)), n100 = hash31(i + float3(1,0,0));
            float n010 = hash31(i + float3(0,1,0)), n110 = hash31(i + float3(1,1,0));
            float n001 = hash31(i + float3(0,0,1)), n101 = hash31(i + float3(1,0,1));
            float n011 = hash31(i + float3(0,1,1)), n111 = hash31(i + float3(1,1,1));
            return lerp(
                lerp(lerp(n000, n100, f.x), lerp(n010, n110, f.x), f.y),
                lerp(lerp(n001, n101, f.x), lerp(n011, n111, f.x), f.y), f.z);
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float3 wn = WorldNormalVector(IN, float3(0, 0, 1));
            float3 blend = pow(abs(wn), 4.0);
            blend /= max(dot(blend, 1.0), 1e-5);
            float3 wp = IN.worldPos;

            // Fine icy fluted normal micro-relief (elongated vertically like frozen waterfall melt!)
            float3 wIce = float3(wp.x, wp.y * 0.42, wp.z) * _Tiling;
            float3 nx = UnpackNormal(tex2D(_BumpMap, wIce.zy));
            float3 ny = UnpackNormal(tex2D(_BumpMap, wIce.xz));
            float3 nz = UnpackNormal(tex2D(_BumpMap, wIce.xy));
            float3 nBlend = nx * blend.x + ny * blend.y + nz * blend.z;
            nBlend.xy *= _BumpScale;
            o.Normal = normalize(nBlend);

            // Subtle cloudy frozen-water depth + ultra-fine crystalline frost sheen (NO thick bright veins!)
            float cloud = noise3(wp * float3(1.6, 0.55, 1.6)) * 0.65 + noise3(wp * 4.5) * 0.35;
            float hairline = (1.0 - smoothstep(0.0, 0.018, abs(noise3(wp * 4.8) - 0.5) * 2.0)) * 0.14;

            // Natural upward rime frost / snow dusting
            float upMask = saturate((wn.y - 0.48) * 2.4);
            float frost = upMask * smoothstep(0.42, 0.72, noise3(wp * 2.1)) * _FrostAmount;

            // Dark translucent glacial slate-teal core (matches Black Myth 小西天 frozen waterfalls!)
            float3 col = lerp(_DeepColor.rgb * (0.70 + 0.65 * cloud), _CrackColor.rgb, hairline + smoothstep(0.58, 0.88, cloud) * 0.18);
            col = lerp(col, _FrostColor.rgb, frost);

            float ndv = saturate(dot(o.Normal, normalize(IN.viewDir)));
            float fresnel = pow(1.0 - ndv, 2.6);

            o.Albedo = col;
            o.Metallic = 0.06 * (1.0 - frost);
            o.Smoothness = lerp(lerp(0.94, 0.68, hairline), 0.24, frost);
            o.Emission = _EdgeColor.rgb * fresnel * _RimStrength * (1.0 - frost * 0.7);
        }
        ENDCG
    }
    Fallback "Standard"
}
