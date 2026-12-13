Shader "Zaomeng/NineHeaven/LavaBasalt_VNext"
{
    Properties
    {
        _Color ("Basalt Tint", Color) = (0.34, 0.32, 0.31, 1)
        _MainTex ("Basalt Albedo", 2D) = "white" {}
        _BumpMap ("Basalt Normal", 2D) = "bump" {}
        _OcclusionMap ("Cavity AO", 2D) = "white" {}
        _TileScale ("World Tile Scale", Range(0.04, 1.0)) = 0.16
        _BumpScale ("Normal Strength", Range(0, 2.2)) = 1.45
        _TriBlend ("Tri-Planar Sharpness", Range(1.5, 8.0)) = 4.8
        _Smoothness ("Rock Smoothness", Range(0, 0.8)) = 0.28

        [Header(Volcanic Ash and Scorched Crevices)]
        _AshColor ("Upward Ash Dust Color", Color) = (0.48, 0.44, 0.41, 1)
        _AshAmount ("Upward Ash Strength", Range(0, 1)) = 0.32
        _CreviceDark ("Crevice Darkening", Range(0, 1)) = 0.55

        [Header(Incandescent Molten Lava Veins)]
        _LavaEnabled ("Enable Lava Veins (0 Off 1 On)", Range(0, 1)) = 1.0
        _LavaCoreColor ("Molten Core HDR Color", Color) = (2.8, 1.15, 0.18, 1)
        _LavaEdgeColor ("Cooling Ember Edge Color", Color) = (1.1, 0.22, 0.04, 1)
        _LavaScale ("Lava Crack World Scale", Range(0.05, 1.2)) = 0.24
        _LavaThreshold ("Lava Crack Threshold", Range(0.55, 0.96)) = 0.78
        _LavaIntensity ("Lava Glow Multiplier", Range(0, 3.0)) = 1.65
        _LavaPulseSpeed ("Lava Pulse Speed", Range(0, 4.0)) = 1.1
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 250

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.5

        sampler2D _MainTex;
        sampler2D _BumpMap;
        sampler2D _OcclusionMap;

        fixed4 _Color;
        float _TileScale;
        half _BumpScale;
        half _TriBlend;
        half _Smoothness;
        fixed4 _AshColor;
        half _AshAmount;
        half _CreviceDark;

        half _LavaEnabled;
        float4 _LavaCoreColor;
        float4 _LavaEdgeColor;
        float _LavaScale;
        half _LavaThreshold;
        half _LavaIntensity;
        float _LavaPulseSpeed;

        struct Input
        {
            float3 worldPos;
            float3 worldNormal;
            INTERNAL_DATA
        };

        float Hash21(float2 p)
        {
            p = frac(p * float2(123.34, 456.21));
            p += dot(p, p + 45.32);
            return frac(p.x * p.y);
        }

        float ValueNoise(float2 p)
        {
            float2 i = floor(p);
            float2 f = frac(p);
            f = f * f * (3.0 - 2.0 * f);
            return lerp(
                lerp(Hash21(i), Hash21(i + float2(1, 0)), f.x),
                lerp(Hash21(i + float2(0, 1)), Hash21(i + float2(1, 1)), f.x),
                f.y
            );
        }

        float Fbm(float2 p)
        {
            float v = 0.54 * ValueNoise(p);
            v += 0.30 * ValueNoise(p * 2.13 + 5.7);
            v += 0.16 * ValueNoise(p * 4.37 + 13.1);
            return v;
        }

        // Sharp ridged crack pattern for authentic cooling basalt magma fissures!
        float RidgeCrack(float2 p)
        {
            float n1 = abs(Fbm(p) * 2.0 - 1.0);
            float n2 = abs(Fbm(p * 2.15 + float2(9.2, 4.7)) * 2.0 - 1.0);
            float ridge = 1.0 - min(n1, n2 * 1.18);
            return pow(saturate(ridge), 3.0);
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float3 wnRaw = WorldNormalVector(IN, float3(0, 0, 1));
            float wnLenSq = dot(wnRaw, wnRaw);
            float3 wn = (wnLenSq > 1e-5) ? (wnRaw * rsqrt(wnLenSq)) : float3(0, 1, 0);

            float3 tRaw = WorldNormalVector(IN, float3(1, 0, 0));
            float3 bRaw = WorldNormalVector(IN, float3(0, 1, 0));
            bool validTBN = (dot(tRaw, tRaw) > 1e-4) && (dot(bRaw, bRaw) > 1e-4);
            float3 tDir = validTBN ? normalize(tRaw) : normalize(cross(abs(wn.y) < 0.99 ? float3(0, 1, 0) : float3(1, 0, 0), wn));
            float3 bDir = validTBN ? normalize(bRaw) : cross(wn, tDir);

            float3 blend = pow(abs(wn), _TriBlend);
            blend /= max(blend.x + blend.y + blend.z, 1e-4);

            float2 uvX = IN.worldPos.zy * _TileScale;
            float2 uvY = IN.worldPos.xz * _TileScale;
            float2 uvZ = IN.worldPos.xy * _TileScale;

            float3 alb = tex2D(_MainTex, uvX).rgb * blend.x
                       + tex2D(_MainTex, uvY).rgb * blend.y
                       + tex2D(_MainTex, uvZ).rgb * blend.z;
            float cavAO = tex2D(_OcclusionMap, uvX).g * blend.x
                        + tex2D(_OcclusionMap, uvY).g * blend.y
                        + tex2D(_OcclusionMap, uvZ).g * blend.z;

            float3 tnX = UnpackScaleNormal(tex2D(_BumpMap, uvX), _BumpScale);
            float3 tnY = UnpackScaleNormal(tex2D(_BumpMap, uvY), _BumpScale);
            float3 tnZ = UnpackScaleNormal(tex2D(_BumpMap, uvZ), _BumpScale);
            float3 nX = float3(wn.x >= 0 ? tnX.z : -tnX.z, tnX.y, tnX.x);
            float3 nY = float3(tnY.x, wn.y >= 0 ? tnY.z : -tnY.z, tnY.y);
            float3 nZ = float3(tnZ.x, tnZ.y, wn.z >= 0 ? tnZ.z : -tnZ.z);
            float3 worldPerturbed = normalize(nX * blend.x + nY * blend.y + nZ * blend.z + wn * 0.35);

            float macro = Fbm(IN.worldPos.xz * 0.08 + IN.worldPos.y * 0.05);
            float3 col = alb * _Color.rgb * lerp(0.84, 1.24, macro);
            col *= lerp(1.0 - _CreviceDark, 1.0, cavAO);

            // Subtle warm volcanic ash settling on top & gently sloped faces (prevents pitch-black basalt!)
            float ashMask = smoothstep(0.42, 0.82, worldPerturbed.y) * _AshAmount * smoothstep(0.20, 0.78, macro);
            col = lerp(col, _AshColor.rgb * lerp(0.88, 1.15, macro), ashMask);

            // Glowing deeply recessed molten basalt ember fissures (narrow realistic magma cracks, ZERO thick cartoon orange lines!)
            float3 lavaEmiss = float3(0, 0, 0);
            if (_LavaEnabled > 0.5)
            {
                float2 warp = float2(Fbm(IN.worldPos.xz * 0.16), Fbm(IN.worldPos.xy * 0.16 + 7.1));
                float crack = RidgeCrack(IN.worldPos.xz * _LavaScale + IN.worldPos.y * (_LavaScale * 0.72) + warp * 0.52);
                // Modulate by macro cluster so fissures form localized cooling magma streams instead of uniform grid
                float cluster = smoothstep(0.28, 0.68, Fbm(IN.worldPos.xz * 0.11 + float2(3.4, -2.1)));
                float crackMasked = crack * lerp(0.84, 1.0, cluster);
                float flowPulse = 0.88 + 0.12 * sin(_Time.y * _LavaPulseSpeed + IN.worldPos.y * 0.8 + macro * 6.28);
                float edgeMask = smoothstep(_LavaThreshold - 0.08, _LavaThreshold + 0.05, crackMasked);
                float coreMask = smoothstep(_LavaThreshold + 0.01, min(0.995, _LavaThreshold + 0.10), crackMasked);
                lavaEmiss = lerp(_LavaEdgeColor.rgb * edgeMask * 0.75, _LavaCoreColor.rgb, coreMask) * edgeMask * _LavaIntensity * flowPulse;
                col = lerp(col, float3(0.10, 0.06, 0.04), edgeMask * 0.65);
            }

            float3 tanNormal = validTBN
                ? normalize(float3(dot(worldPerturbed, tDir), dot(worldPerturbed, bDir), max(0.08, dot(worldPerturbed, wn))))
                : float3(0, 0, 1);

            o.Albedo = col;
            o.Normal = tanNormal;
            o.Metallic = 0.0;
            o.Smoothness = saturate(_Smoothness * (1.0 - ashMask * 0.6));
            o.Occlusion = saturate(cavAO);
            o.Emission = lavaEmiss;
            o.Alpha = 1.0;
        }
        ENDCG
    }
    FallBack "Standard"
}
