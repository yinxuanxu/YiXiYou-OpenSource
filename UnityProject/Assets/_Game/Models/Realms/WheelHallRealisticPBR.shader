Shader "YiXiYou/Carved Hall Realistic PBR"
{
    Properties
    {
        _Color ("Base Tint", Color) = (1, 1, 1, 1)
        _MainTex ("Albedo (RGB)", 2D) = "white" {}
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Strength", Range(0, 2.5)) = 1.30
        _MSMap ("Metallic(R) Smoothness(A)", 2D) = "black" {}
        _AOMap ("Cavity AO (R)", 2D) = "white" {}
        _Tiling ("World Triplanar Tiling", Float) = 0.45
        _Metallic ("Metallic Mult", Range(0, 1)) = 0.0
        _SmoothnessBias ("Smoothness Bias", Range(-0.5, 0.5)) = 0.06
        _AOStrength ("Crevice AO Depth", Range(0, 1)) = 0.72
        [Header(Dampness and Moss)]
        _Wetness ("Horizontal Wetness Sheen", Range(0, 1)) = 0.42
        _MossStrength ("Upward Moss Amount", Range(0, 1)) = 0.22
        _MossColor ("Moss Tint", Color) = (0.055, 0.090, 0.045, 1)
        [Header(Cavern Grazing Sheen)]
        _RimStrength ("Cavern Rim Sheen", Range(0, 0.4)) = 0.085
        _RimColor ("Cavern Rim Tint", Color) = (0.34, 0.42, 0.50, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 300

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma multi_compile_instancing
        #pragma target 3.5

        sampler2D _MainTex, _BumpMap, _MSMap, _AOMap;
        fixed4 _Color, _MossColor, _RimColor;
        float _Tiling, _BumpScale, _Metallic, _SmoothnessBias, _AOStrength;
        float _Wetness, _MossStrength, _RimStrength;

        struct Input
        {
            float3 worldPos;
            float3 worldNormal;
            float3 viewDir;
            INTERNAL_DATA
        };

        float hash21(float2 p)
        {
            p = frac(p * float2(123.34, 456.21));
            p += dot(p, p + 45.32);
            return frac(p.x * p.y);
        }

        float noise2D(float2 p)
        {
            float2 i = floor(p);
            float2 f = frac(p);
            f = f * f * (3.0 - 2.0 * f);
            float a = hash21(i);
            float b = hash21(i + float2(1, 0));
            float c = hash21(i + float2(0, 1));
            float d = hash21(i + float2(1, 1));
            return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
        }

        float3 triplanarColor(sampler2D tex, float3 wp, float3 w)
        {
            float3 cx = tex2D(tex, wp.zy * _Tiling).rgb;
            float3 cy = tex2D(tex, wp.xz * _Tiling).rgb;
            float3 cz = tex2D(tex, wp.xy * _Tiling).rgb;
            return cx * w.x + cy * w.y + cz * w.z;
        }

        float4 triplanarRGBA(sampler2D tex, float3 wp, float3 w)
        {
            float4 cx = tex2D(tex, wp.zy * _Tiling);
            float4 cy = tex2D(tex, wp.xz * _Tiling);
            float4 cz = tex2D(tex, wp.xy * _Tiling);
            return cx * w.x + cy * w.y + cz * w.z;
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float3 wn = WorldNormalVector(IN, float3(0, 0, 1));
            float3 blend = pow(abs(wn), 4.0);
            blend /= max(dot(blend, 1.0), 1e-5);

            float3 wp = IN.worldPos;
            float3 albedo = triplanarColor(_MainTex, wp, blend) * _Color.rgb;
            float4 ms = triplanarRGBA(_MSMap, wp, blend);
            float ao = triplanarColor(_AOMap, wp, blend).r;

            // Macro low-frequency stone/damp variation to break large-wall repetition
            float macro = noise2D(wp.xz * 0.14 + wp.y * 0.08) * 0.6 + noise2D(wp.xy * 0.31) * 0.4;
            albedo *= lerp(0.82, 1.12, macro);

            // World-space triplanar normal detail
            float3 nx = UnpackNormal(tex2D(_BumpMap, wp.zy * _Tiling));
            float3 ny = UnpackNormal(tex2D(_BumpMap, wp.xz * _Tiling));
            float3 nz = UnpackNormal(tex2D(_BumpMap, wp.xy * _Tiling));
            float3 nBlend = nx * blend.x + ny * blend.y + nz * blend.z;
            nBlend.xy *= _BumpScale;
            o.Normal = normalize(nBlend);

            // Crevice AO
            float aoFactor = lerp(1.0, ao, _AOStrength);
            albedo *= aoFactor;

            // Upward-facing damp puddles & subtle cavern moss
            float upMask = saturate((wn.y - 0.52) * 2.4);
            float puddleNoise = noise2D(wp.xz * 0.40) * 0.65 + noise2D(wp.xz * 1.25) * 0.35;
            float wet = upMask * smoothstep(0.45, 0.66, puddleNoise) * _Wetness;
            float moss = upMask * smoothstep(0.52, 0.74, 1.0 - puddleNoise) * _MossStrength;

            albedo = lerp(albedo, _MossColor.rgb * (0.65 + 0.50 * ao), moss);
            albedo *= (1.0 - wet * 0.42);

            float smoothVal = saturate(ms.a + _SmoothnessBias);
            smoothVal = lerp(smoothVal, 0.86, wet);
            smoothVal = lerp(smoothVal, 0.14, moss);

            // Subtle dark-cavern grazing rim sheen so wet stone & bronze keep silhouette depth without a bright skybox
            float ndv = saturate(dot(o.Normal, normalize(IN.viewDir)));
            float fresnel = pow(1.0 - ndv, 3.2);
            float rimWeight = _RimStrength * (0.30 + 0.70 * smoothVal) * (0.35 + 0.65 * aoFactor);

            o.Albedo = albedo;
            o.Metallic = saturate(_Metallic * lerp(0.55, 1.0, ms.r)) * (1.0 - moss);
            o.Smoothness = smoothVal;
            o.Occlusion = aoFactor;
            o.Emission = _RimColor.rgb * fresnel * rimWeight;
        }
        ENDCG
    }
    Fallback "Standard"
}
