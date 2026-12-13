Shader "Zaomeng/NineHeaven/SnowStone_VNext"
{
    Properties
    {
        _Color ("Base Stone Tint", Color) = (0.76, 0.79, 0.84, 1)
        _MainTex ("Stone Albedo", 2D) = "white" {}
        _BumpMap ("Stone Normal", 2D) = "bump" {}
        _OcclusionMap ("Cavity AO", 2D) = "white" {}
        _UseMeshUV ("Use Mesh UV (0 Triplanar 1 MeshUV)", Range(0, 1)) = 0.0
        _TileScale ("World Tile Scale", Range(0.04, 1.0)) = 0.22
        _BumpScale ("Normal Strength", Range(0, 2.2)) = 1.35
        _TriBlend ("Tri-Planar Sharpness", Range(1.5, 8.0)) = 4.6

        [Header(Alpine Snow Blanket and Glaze)]
        _SnowColor ("Sunlit Alpine Snow Color", Color) = (0.93, 0.96, 1.00, 1)
        _SnowShadowColor ("Cool Snow Shadow Tint", Color) = (0.68, 0.77, 0.89, 1)
        _SnowAmount ("Snow Coverage Strength", Range(0, 1.2)) = 0.88
        _SnowThreshold ("Snow Upward Slope Threshold", Range(0.15, 0.88)) = 0.46
        _SnowSoftness ("Snow Transition Softness", Range(0.04, 0.35)) = 0.14
        _SnowDriftScale ("Snow Drift Noise Scale", Range(0.04, 0.6)) = 0.14
        _SparkleStrength ("Micro Snow Glint Strength", Range(0, 0.6)) = 0.22
        _IceGloss ("Frosty Glaze Smoothness", Range(0, 0.85)) = 0.42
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
        half _UseMeshUV;
        float _TileScale;
        half _BumpScale;
        half _TriBlend;

        fixed4 _SnowColor;
        fixed4 _SnowShadowColor;
        half _SnowAmount;
        half _SnowThreshold;
        half _SnowSoftness;
        float _SnowDriftScale;
        half _SparkleStrength;
        half _IceGloss;

        struct Input
        {
            float2 uv_MainTex;
            float3 worldPos;
            float3 worldNormal;
            INTERNAL_DATA
        };

        float Hash21(float2 p)
        {
            p = frac(p * float2(127.1, 311.7));
            p += dot(p, p + 34.5);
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
            return 0.56 * ValueNoise(p) + 0.28 * ValueNoise(p * 2.17 + 7.1) + 0.16 * ValueNoise(p * 4.5 + 15.3);
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float3 wnRaw = WorldNormalVector(IN, float3(0, 0, 1));
            float3 wn = (dot(wnRaw, wnRaw) > 1e-5) ? normalize(wnRaw) : float3(0, 1, 0);
            float3 tRaw = WorldNormalVector(IN, float3(1, 0, 0));
            float3 bRaw = WorldNormalVector(IN, float3(0, 1, 0));
            bool validTBN = (dot(tRaw, tRaw) > 1e-4) && (dot(bRaw, bRaw) > 1e-4);
            float3 tDir = validTBN ? normalize(tRaw) : normalize(cross(abs(wn.y) < 0.99 ? float3(0, 1, 0) : float3(1, 0, 0), wn));
            float3 bDir = validTBN ? normalize(bRaw) : cross(wn, tDir);

            float3 alb;
            float cavAO;
            float3 worldPerturbed;

            if (_UseMeshUV > 0.5)
            {
                alb = tex2D(_MainTex, IN.uv_MainTex).rgb;
                cavAO = tex2D(_OcclusionMap, IN.uv_MainTex).g;
                float3 tn = UnpackScaleNormal(tex2D(_BumpMap, IN.uv_MainTex), _BumpScale);
                worldPerturbed = normalize(tDir * tn.x + bDir * tn.y + wn * max(0.08, tn.z));
            }
            else
            {
                float3 blend = pow(abs(wn), _TriBlend);
                blend /= max(blend.x + blend.y + blend.z, 1e-4);
                float2 uvX = IN.worldPos.zy * _TileScale;
                float2 uvY = IN.worldPos.xz * _TileScale;
                float2 uvZ = IN.worldPos.xy * _TileScale;
                alb = tex2D(_MainTex, uvX).rgb * blend.x + tex2D(_MainTex, uvY).rgb * blend.y + tex2D(_MainTex, uvZ).rgb * blend.z;
                cavAO = tex2D(_OcclusionMap, uvX).g * blend.x + tex2D(_OcclusionMap, uvY).g * blend.y + tex2D(_OcclusionMap, uvZ).g * blend.z;
                float3 tnX = UnpackScaleNormal(tex2D(_BumpMap, uvX), _BumpScale);
                float3 tnY = UnpackScaleNormal(tex2D(_BumpMap, uvY), _BumpScale);
                float3 tnZ = UnpackScaleNormal(tex2D(_BumpMap, uvZ), _BumpScale);
                float3 nX = float3(wn.x >= 0 ? tnX.z : -tnX.z, tnX.y, tnX.x);
                float3 nY = float3(tnY.x, wn.y >= 0 ? tnY.z : -tnY.z, tnY.y);
                float3 nZ = float3(tnZ.x, tnZ.y, wn.z >= 0 ? tnZ.z : -tnZ.z);
                worldPerturbed = normalize(nX * blend.x + nY * blend.y + nZ * blend.z + wn * 0.35);
            }

            float drift = Fbm(IN.worldPos.xz * _SnowDriftScale + IN.worldPos.y * 0.06);
            float microSnow = Fbm(IN.worldPos.xz * 1.45 + float2(3.1, 8.7));

            float3 stoneCol = alb * _Color.rgb * lerp(0.82, 1.12, drift);
            stoneCol *= lerp(0.68, 1.0, cavAO);

            // Thick fluffy alpine snow blanket capping all horizontal & gently sloped faces (EXACT T5.png!)
            float upSignal = worldPerturbed.y * 0.70 + wn.y * 0.30 + (drift - 0.5) * 0.32;
            float snowMask = smoothstep(_SnowThreshold, _SnowThreshold + _SnowSoftness, upSignal) * saturate(_SnowAmount);
            float3 snowCol = lerp(_SnowShadowColor.rgb, _SnowColor.rgb, smoothstep(0.22, 0.82, microSnow * 0.55 + wn.y * 0.45));
            float3 finalCol = lerp(stoneCol, snowCol, snowMask);

            // Soft snow pillow normal smoothing + subtle Fresnel sky-blue winter bounce
            float3 finalN = normalize(lerp(worldPerturbed, wn, snowMask * 0.72));
            float3 viewWorld = normalize(_WorldSpaceCameraPos - IN.worldPos);
            float fresnel = pow(1.0 - saturate(dot(finalN, viewWorld)), 2.8);
            float sparkle = pow(Hash21(floor(IN.worldPos.xz * 26.0 + IN.worldPos.y * 12.0)), 14.0) * _SparkleStrength * snowMask;

            float3 tanNormal = validTBN
                ? normalize(float3(dot(finalN, tDir), dot(finalN, bDir), max(0.08, dot(finalN, wn))))
                : float3(0, 0, 1);

            o.Albedo = finalCol;
            o.Normal = tanNormal;
            o.Metallic = 0.0;
            o.Smoothness = lerp(_IceGloss, 0.36, snowMask);
            o.Occlusion = lerp(saturate(cavAO), 1.0, snowMask * 0.65);
            o.Emission = _SnowShadowColor.rgb * (fresnel * 0.14 * snowMask) + float3(0.95, 0.98, 1.0) * sparkle;
            o.Alpha = 1.0;
        }
        ENDCG
    }
    FallBack "Standard"
}
