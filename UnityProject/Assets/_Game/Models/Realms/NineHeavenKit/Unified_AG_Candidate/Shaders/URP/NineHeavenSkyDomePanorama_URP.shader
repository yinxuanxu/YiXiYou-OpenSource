Shader "Zaomeng/NineHeaven/PanoramaSky_URP"
{
    Properties
    {
        _SkyTex ("Overcast Upper Sky Panorama", 2D) = "white" {}
        _Tint ("Sky Tint", Color) = (0.98, 0.99, 1.02, 1)
        _HorizonColor ("Lower Horizon Mist Color", Color) = (0.85, 0.89, 0.94, 1)
        _LowerMistColor ("Below Horizon Cloud Mist", Color) = (0.76, 0.82, 0.88, 1)
        _Exposure ("Exposure", Range(0.5, 2.0)) = 1.08
        _Rotation ("Yaw Rotation (deg)", Range(0, 360)) = 18
        _RawPreserve ("Preserve Raw Dramatic Sky (0 Overcast, 1 Raw)", Range(0, 1)) = 0.0

        [Header(V32 High Heaven Golden Dusk Atmospheric Dome)]
        _DuskGlowStrength ("Celestial Dusk Dome Blend (0 Off, 1 Epic Dusk)", Range(0, 1)) = 0.0
        _DuskHorizonColor ("Dusk Molten Gold Horizon", Color) = (1.00, 0.68, 0.36, 1)
        _DuskMidColor ("Dusk Rose-Amber Mid Sky", Color) = (0.68, 0.52, 0.56, 1)
        _DuskZenithColor ("Dusk Imperial Twilight Zenith", Color) = (0.16, 0.24, 0.42, 1)
        _DuskSunColor ("Dusk Sun Shaft Aura", Color) = (1.00, 0.84, 0.54, 1)

        [Header(V36 Physical Rayleigh Mie Atmosphere and 3D Volumetric Clouds)]
        _PhysAtmosBlend ("Physical Atmosphere Blend (0 Legacy, 1 Physical)", Range(0, 1)) = 0.86
        _ZenithColor ("Physical Zenith Color", Color) = (0.14, 0.34, 0.68, 1)
        _MidSkyColor ("Physical Mid-Sky Color", Color) = (0.46, 0.66, 0.88, 1)
        _SunDiscColor ("Physical Solar Disc & Aureole", Color) = (1.22, 1.08, 0.88, 1)
        _SunDiscSize ("Sun Disc Angular Radius", Range(0.005, 0.08)) = 0.017
        _VolCloudBlend ("3D Volumetric Clouds Blend", Range(0, 1)) = 0.92
        _CloudCoverage ("Cloud Coverage", Range(0.15, 0.90)) = 0.50
        _CloudDensity ("Cloud Optical Density", Range(0.2, 2.8)) = 1.22
        _CloudLitColor ("Cloud Sunlit Crest Color", Color) = (1.06, 1.03, 0.98, 1)
        _CloudDarkColor ("Cloud Deep Under-Shadow Color", Color) = (0.34, 0.43, 0.56, 1)
        _CloudSpeed ("Cloud Wind Drift Speed", Range(0.0, 0.15)) = 0.018
        _CloudScale ("Cloud Layer Scale", Range(0.4, 2.5)) = 1.0
        _PanoramaBlend ("Legacy Panorama Detail Mix", Range(0, 1)) = 0.10
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Background"
            "RenderType" = "Background"
            "PreviewType" = "Skybox"
        }
        Cull Off
        ZWrite Off

        Pass
        {
            Name "PanoramaSky"
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_SkyTex); SAMPLER(sampler_SkyTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float4 _HorizonColor;
                float4 _LowerMistColor;
                float _Exposure;
                float _Rotation;
                float _RawPreserve;
                float _DuskGlowStrength;
                float4 _DuskHorizonColor;
                float4 _DuskMidColor;
                float4 _DuskZenithColor;
                float4 _DuskSunColor;

                float _PhysAtmosBlend;
                float4 _ZenithColor;
                float4 _MidSkyColor;
                float4 _SunDiscColor;
                float _SunDiscSize;
                float _VolCloudBlend;
                float _CloudCoverage;
                float _CloudDensity;
                float4 _CloudLitColor;
                float4 _CloudDarkColor;
                float _CloudSpeed;
                float _CloudScale;
                float _PanoramaBlend;
            CBUFFER_END

            // V78 Global Real-Time Day/Night Time-of-Day Uniforms (default _NH_TOD_Active = 0 -> 100% legacy parity!)
            float  _NH_TOD_Active;
            float  _NH_TOD_NightAmount;
            float  _NH_TOD_StarStrength;
            float  _NH_TOD_SunVis;
            float4 _NH_TOD_Zenith;
            float4 _NH_TOD_Mid;
            float4 _NH_TOD_Horizon;
            float4 _NH_TOD_LowerMist;
            float4 _NH_TOD_CloudLit;
            float4 _NH_TOD_CloudDark;
            float4 _NH_TOD_SunCol;
            float4 _NH_TOD_SunDir;
            float4 _NH_TOD_MoonDir;
            float4 _NH_TOD_MoonCol;

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            float SkyHash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.5);
                return frac(p.x * p.y);
            }

            float SkyHash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float SkyNoise2(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(SkyHash21(i), SkyHash21(i + float2(1, 0)), f.x),
                            lerp(SkyHash21(i + float2(0, 1)), SkyHash21(i + float2(1, 1)), f.x), f.y);
            }

            float SkyNoise3(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float n000 = SkyHash31(i + float3(0, 0, 0));
                float n100 = SkyHash31(i + float3(1, 0, 0));
                float n010 = SkyHash31(i + float3(0, 1, 0));
                float n110 = SkyHash31(i + float3(1, 1, 0));
                float n001 = SkyHash31(i + float3(0, 0, 1));
                float n101 = SkyHash31(i + float3(1, 0, 1));
                float n011 = SkyHash31(i + float3(0, 1, 1));
                float n111 = SkyHash31(i + float3(1, 1, 1));
                float nx00 = lerp(n000, n100, f.x);
                float nx10 = lerp(n010, n110, f.x);
                float nx01 = lerp(n001, n101, f.x);
                float nx11 = lerp(n011, n111, f.x);
                return lerp(lerp(nx00, nx10, f.y), lerp(nx01, nx11, f.y), f.z);
            }

            float SkyFbm2(float2 p)
            {
                float v = 0.0, a = 0.52;
                [unroll]
                for (int k = 0; k < 4; k++)
                {
                    v += a * SkyNoise2(p);
                    p = p * 2.06 + float2(9.3, 4.7);
                    a *= 0.49;
                }
                return v;
            }

            // 3D billowing cumulus density (rounded cauliflower tops + flatter shadowed undersides)
            float SampleVolumetricCloud(float3 p, float hNorm, float coverage, float drift)
            {
                float3 q = p * float3(0.24, 0.34, 0.24) + float3(drift, 0.0, -drift * 0.58);
                // Domain-warp macro cloud banks for natural mountain-ridge cumulus formations
                float w = SkyNoise2(q.xz * 0.65 + float2(3.1, 7.7));
                float3 qw = q + float3((w - 0.5) * 1.15, 0.0, (0.5 - w) * 0.95);

                float baseShape = 0.62 * SkyNoise3(qw)
                                + 0.26 * SkyNoise3(qw * 2.13 + float3(5.2, 1.7, 9.4))
                                + 0.12 * SkyNoise2(qw.xz * 4.35 + float2(11.3, 2.8) + hNorm * 1.4);

                // Cumulus vertical anvil silhouette: crisp base around h=0.14, puffy billow peak at h=0.45..0.85
                float heightProfile = smoothstep(0.0, 0.16, hNorm) * smoothstep(1.0, 0.30, hNorm);
                float baseDensity = baseShape * heightProfile;

                // Erosion at upper ridges gives crisp real-world sunlit puffs instead of blurry blobs
                float erode = SkyNoise2(qw.xz * 3.45 + float2(-drift * 0.4, drift * 0.3) + hNorm * 1.6);
                float thresh = lerp(0.56, 0.19, saturate(coverage));
                float d = saturate((baseDensity - thresh) / max(0.08, 1.0 - thresh));
                d = saturate(d - erode * 0.20 * (1.0 - d) * smoothstep(0.2, 0.9, hNorm));
                return d;
            }

            // Dual-lobe Henyey-Greenstein phase function (physical Mie silver-lining + warm backscatter)
            float PhaseHG(float cosTheta, float g)
            {
                float g2 = g * g;
                return (1.0 - g2) / max(0.001, 4.0 * PI * pow(abs(1.0 + g2 - 2.0 * g * cosTheta), 1.5));
            }

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.dir = IN.positionOS.xyz;
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float3 d = normalize(IN.dir);
                float rad = _Rotation * 0.01745329;
                float cs = cos(rad), sn = sin(rad);
                float3 rd = float3(d.x * cs - d.z * sn, d.y, d.x * sn + d.z * cs);

                Light mainLight = GetMainLight();
                float todW = saturate(_NH_TOD_Active);
                float3 sunDir = (todW > 0.001 && dot(_NH_TOD_SunDir.xyz, _NH_TOD_SunDir.xyz) > 0.01)
                    ? normalize(_NH_TOD_SunDir.xyz) : normalize(mainLight.direction);
                float3 activeLightDir = normalize(mainLight.direction);
                // Normalize URP pre-multiplied HDR light color (e.g. 3.55 intensity) to pure chromatic tint so sky & clouds NEVER blow out to milky white!
                float3 sunChroma = mainLight.color / max(1.0, max(mainLight.color.r, max(mainLight.color.g, mainLight.color.b)));
                float cosTheta = dot(d, sunDir);
                float cosActive = dot(d, activeLightDir);
                float sunDot = saturate(cosTheta);
                float elev = asin(clamp(d.y, -1.0, 1.0)) / (0.5 * PI);
                float ePos = saturate(elev);

                // --- 1. Legacy Panorama Sky (kept as subtle organic cloud-grain / fallback blend) ---
                float u = atan2(rd.x, rd.z) / (2.0 * PI) + 0.5;
                float v = saturate(elev * 1.55);
                float3 rawSky = SAMPLE_TEXTURE2D(_SkyTex, sampler_SkyTex, float2(u, v)).rgb;
                float rawLum = dot(rawSky, float3(0.299, 0.587, 0.114));
                float3 legacyCol = lerp(lerp(float3(0.36, 0.43, 0.52), float3(1.12, 1.16, 1.20), smoothstep(0.08, 0.88, rawLum)), rawSky, _RawPreserve) * _Tint.rgb * _Exposure;

                // --- 2. Physically-Based Rayleigh + Mie Atmospheric Dome ---
                // Automatically respects per-tier palette, V32 dusk palette, AND V78 real-time 24h Time-of-Day override!
                float duskT = saturate(_DuskGlowStrength);
                float3 zenithCol  = lerp(_ZenithColor.rgb * _Tint.rgb, _DuskZenithColor.rgb, duskT);
                float3 midSkyCol  = lerp(_MidSkyColor.rgb * _Tint.rgb, _DuskMidColor.rgb, duskT);
                float3 horizCol   = lerp(_HorizonColor.rgb, _DuskHorizonColor.rgb, duskT * 0.88);
                float3 sunCol     = lerp(_SunDiscColor.rgb * lerp(float3(1,1,1), sunChroma, 0.45), _DuskSunColor.rgb * 1.05, duskT);
                float3 cloudLit   = lerp(_CloudLitColor.rgb * lerp(float3(1,1,1), sunChroma, 0.35), lerp(_DuskHorizonColor.rgb * 1.04, _DuskSunColor.rgb * 1.08, 0.55), duskT * 0.85);
                float3 cloudDark  = lerp(_CloudDarkColor.rgb, lerp(_DuskZenithColor.rgb * 0.92, _DuskMidColor.rgb * 0.72, 0.45), duskT * 0.85);
                float3 lowerMistBase = _LowerMistColor.rgb;
                float  sunVisScale = 1.0;

                if (todW > 0.001)
                {
                    zenithCol     = lerp(zenithCol,     _NH_TOD_Zenith.rgb,    todW);
                    midSkyCol     = lerp(midSkyCol,     _NH_TOD_Mid.rgb,       todW);
                    horizCol      = lerp(horizCol,      _NH_TOD_Horizon.rgb,   todW);
                    lowerMistBase = lerp(lowerMistBase, _NH_TOD_LowerMist.rgb, todW);
                    cloudLit      = lerp(cloudLit,      _NH_TOD_CloudLit.rgb,  todW);
                    cloudDark     = lerp(cloudDark,     _NH_TOD_CloudDark.rgb, todW);
                    sunCol        = lerp(sunCol,        _NH_TOD_SunCol.rgb,    todW);
                    sunVisScale   = lerp(1.0, saturate(_NH_TOD_SunVis), todW);
                }

                // Physical optical airmass -> authentic deep zenith to luminous scattered horizon
                float airMass = 1.0 / (max(d.y, 0.0) + 0.135);
                float rayleighGrad = exp(-0.24 * airMass); // 0 near horizon, ~0.85 at zenith
                float sunAzimuth = pow(saturate(cosTheta * 0.5 + 0.5), 1.65) * sunVisScale;

                float3 horizLit = lerp(horizCol * 0.88, lerp(horizCol * 0.96, sunCol * 0.82, 0.38), sunAzimuth);
                float3 skyMidBlend = lerp(horizLit, midSkyCol, smoothstep(0.015, 0.24, ePos));
                float3 physSky = lerp(skyMidBlend, zenithCol, smoothstep(0.14, 0.76, rayleighGrad));

                // V38.2 Physical Mie Solar Corona + Radiant HDR Solar Core (fades cleanly below horizon at night!)
                float mieBroad = pow(sunDot, 4.0) * 0.18 + pow(sunDot, 18.0) * 0.34;
                float mieCorona = pow(sunDot, 160.0) * 1.15 + pow(sunDot, 420.0) * 1.65;
                float horizonMistGlow = exp(-abs(d.y - 0.015) * 16.0) * (0.09 + 0.26 * sunAzimuth);
                physSky += sunCol * (mieBroad * 0.28 + mieCorona * 0.65 + horizonMistGlow * 0.18) * sunVisScale;

                // Crisp anti-aliased HDR Solar Disc (> 1.4 HDR core catches clean ACES bloom halo!)
                float sunAngle = acos(clamp(cosTheta, -1.0, 1.0));
                float sunDiscMask = smoothstep(_SunDiscSize * 1.45, _SunDiscSize * 0.38, sunAngle) * smoothstep(-0.02, 0.04, d.y) * sunVisScale;
                float3 sunDiscRadiance = sunCol * (sunDiscMask * 4.4);

                // V78 Celestial Night Dome: Luminous Full Moon (with subtle lunar maria), Soft Jade-Silver Halo,
                // Multi-Layer Twinkling Starfield & Faint Milky Way Band (physically occluded behind 3D clouds!)
                float3 nightCelestial = float3(0, 0, 0);
                if (todW > 0.001 && _NH_TOD_StarStrength > 0.005 && d.y > -0.02)
                {
                    float nightVis = saturate(_NH_TOD_StarStrength) * todW * smoothstep(-0.01, 0.14, d.y);
                    float3 mDir = normalize(_NH_TOD_MoonDir.xyz);
                    float moonCos = dot(d, mDir);
                    float moonDot = saturate(moonCos);
                    float moonAng = acos(clamp(moonCos, -1.0, 1.0));
                    float moonRad = 0.036;
                    float moonDisc = smoothstep(moonRad * 1.14, moonRad * 0.86, moonAng) * smoothstep(-0.01, 0.05, mDir.y);

                    // Subtle carved lunar craters/maria texture across moon face
                    float3 mRight = normalize(cross(abs(mDir.y) < 0.95 ? float3(0, 1, 0) : float3(1, 0, 0), mDir));
                    float3 mUp = cross(mDir, mRight);
                    float2 moonUV = float2(dot(d, mRight), dot(d, mUp)) / max(moonRad, 0.001);
                    float maria = SkyFbm2(moonUV * 2.1 + float2(1.7, 3.4));
                    float limbDark = sqrt(saturate(1.0 - dot(moonUV, moonUV) * 0.62));
                    float3 moonSurface = _NH_TOD_MoonCol.rgb * lerp(0.68, 1.22, smoothstep(0.26, 0.72, maria)) * lerp(0.76, 1.10, limbDark);
                    float moonHalo = (pow(moonDot, 12.0) * 0.12 + pow(moonDot, 68.0) * 0.36 + pow(moonDot, 260.0) * 0.85) * smoothstep(-0.04, 0.08, mDir.y);

                    // Crisp 2-tier procedural starfield projected onto stable celestial dome (zero pole stretching!)
                    float3 starP = d * 145.0;
                    float3 cell1 = floor(starP);
                    float3 frac1 = frac(starP) - 0.5;
                    float r1 = SkyHash31(cell1);
                    float3 jitter1 = (float3(SkyHash31(cell1 + 11.7), SkyHash31(cell1 + 29.3), SkyHash31(cell1 + 47.1)) - 0.5) * 0.52;
                    float dist1 = length(frac1 - jitter1);
                    float star1 = step(0.980, r1) * smoothstep(0.22, 0.03, dist1) * (0.65 + 0.35 * sin(_Time.y * (1.8 + r1 * 4.5) + r1 * 62.8));

                    float3 starP2 = d * 260.0;
                    float3 cell2 = floor(starP2);
                    float3 frac2 = frac(starP2) - 0.5;
                    float r2 = SkyHash31(cell2 + 73.1);
                    float dist2 = length(frac2);
                    float star2 = step(0.978, r2) * smoothstep(0.24, 0.04, dist2) * (0.55 + 0.45 * sin(_Time.y * (2.2 + r2 * 5.2) + r2 * 41.0)) * 0.65;

                    float3 starTint = lerp(float3(0.76, 0.88, 1.00), float3(1.00, 0.90, 0.72), frac(r1 * 19.3));
                    float moonGlareMask = 1.0 - saturate(pow(moonDot, 16.0) * 1.4);

                    // Subtle mythic Milky Way galactic dust ribbon arching across upper sky
                    float mwAxis = abs(dot(d, normalize(float3(0.42, 0.46, 0.78))));
                    float mwBand = exp(-mwAxis * mwAxis * 14.0) * smoothstep(0.10, 0.44, d.y);
                    float mwNoise = SkyFbm2(float2(atan2(d.x, d.z) * 2.2, d.y * 4.5));
                    float3 milkyWay = float3(0.065, 0.115, 0.210) * (mwBand * smoothstep(0.30, 0.82, mwNoise) * 0.75 * moonGlareMask);

                    nightCelestial += milkyWay * nightVis;
                    nightCelestial += starTint * ((star1 * 3.4 + star2 * 1.7) * nightVis * moonGlareMask);
                    nightCelestial += _NH_TOD_MoonCol.rgb * (moonHalo * nightVis * 0.52);
                    nightCelestial += moonSurface * (moonDisc * 3.80 * saturate(_NH_TOD_StarStrength) * todW);
                }

                // --- 3. 3D Raymarched Volumetric Cumulus + High Cirrus Cloud Deck ---
                float cloudTrans = 1.0;
                float3 cloudRadiance = float3(0, 0, 0);

                if (_VolCloudBlend > 0.001 && d.y > -0.015)
                {
                    // Intersect curved atmospheric shell (keeps true perspective convergence near horizon!)
                    float yEff = max(d.y, 0.032);
                    float earthR = 140.0;
                    float shellBase = 2.6 * _CloudScale;
                    float shellTop  = 6.4 * _CloudScale;
                    float tStart = (sqrt(earthR * earthR * yEff * yEff + 2.0 * earthR * shellBase + shellBase * shellBase) - earthR * yEff);
                    float tEnd   = (sqrt(earthR * earthR * yEff * yEff + 2.0 * earthR * shellTop  + shellTop  * shellTop ) - earthR * yEff);
                    tEnd = min(tEnd, tStart + 28.0 * _CloudScale);

                    float drift = _Time.y * _CloudSpeed;
                    // Per-pixel blue/IGN jitter removes any step slicing at low step counts
                    float jitter = frac(52.9829189 * frac(dot(IN.positionCS.xy, float2(0.06711056, 0.00583715))));

                    const int STEPS = 8;
                    float dt = (tEnd - tStart) / STEPS;
                    float hgPhase = lerp(PhaseHG(cosActive, 0.68), PhaseHG(cosActive, -0.22), 0.25);
                    float silverLining = saturate(hgPhase * 2.8);
                    float3 cloudSilverCol = lerp(sunCol, _NH_TOD_MoonCol.rgb * 0.62, saturate(_NH_TOD_NightAmount) * todW);
                    float effCoverage = max(0.18, _CloudCoverage - todW * saturate(_NH_TOD_NightAmount) * 0.24);

                    [loop]
                    for (int i = 0; i < STEPS; i++)
                    {
                        float hNorm = (i + jitter) / STEPS;
                        float t = lerp(tStart, tEnd, hNorm);
                        float3 samplePos = d * t;
                        float dens = SampleVolumetricCloud(samplePos, hNorm, effCoverage, drift);

                        if (dens > 0.003)
                        {
                            // 2-tap directional light march toward active celestial body (Sun by day, Moon by night!)
                            float3 lPos1 = samplePos + activeLightDir * (0.95 * _CloudScale);
                            float3 lPos2 = samplePos + activeLightDir * (2.35 * _CloudScale);
                            float h1 = saturate(hNorm + activeLightDir.y * 0.22);
                            float h2 = saturate(hNorm + activeLightDir.y * 0.48);
                            float lightOD = (SampleVolumetricCloud(lPos1, h1, effCoverage, drift) * 0.9
                                           + SampleVolumetricCloud(lPos2, h2, effCoverage, drift) * 1.35) * _CloudDensity;

                            float beer = exp(-lightOD * 1.45);
                            // Multiple-scattering octave approximation (real clouds glow softly inside instead of looking like dark smoke!)
                            float multiScatter = max(beer, exp(-lightOD * 0.38) * 0.48);
                            float powder = 1.0 - exp(-dens * 3.8);
                            float topHeightLight = lerp(0.55, 1.15, smoothstep(0.05, 0.85, hNorm));

                            float directLit = saturate(multiScatter * lerp(0.55, 1.0, powder) * topHeightLight);
                            float3 stepCol = lerp(cloudDark * lerp(0.82, 1.08, hNorm), cloudLit, directLit);
                            // Crisp physical Mie silver-lining glow on cloud rims around the sun or moon!
                            stepCol += cloudSilverCol * (silverLining * multiScatter * (0.38 + 0.52 * hNorm) * 0.42);

                            float stepAlpha = 1.0 - exp(-dens * _CloudDensity * (dt * 0.24));
                            cloudRadiance += cloudTrans * stepCol * stepAlpha;
                            cloudTrans *= (1.0 - stepAlpha);
                            if (cloudTrans < 0.02) break;
                        }
                    }

                    // High-altitude backlit wispy cirrus streaks above the main cumulus layer
                    float2 cirrusUV = d.xz / (max(d.y, 0.08) + 0.18);
                    float cWarp = SkyFbm2(cirrusUV * 0.55 + float2(drift * 0.35, -drift * 0.2));
                    float cirrus = SkyFbm2(cirrusUV * float2(1.45, 0.72) + float2(cWarp * 0.9 + drift * 0.7, -cWarp * 0.6));
                    float cirrusMask = smoothstep(0.54, 0.84, cirrus) * smoothstep(0.06, 0.26, d.y) * smoothstep(0.95, 0.35, d.y) * 0.34;
                    float3 cirrusCol = lerp(cloudLit * 0.95, cloudSilverCol * 1.15, saturate(saturate(cosActive) * 0.7 + 0.15));

                    // Aerial horizon fade so distant volumetric clouds dissolve naturally into horizon mist
                    float horizCloudFade = smoothstep(0.005, 0.15, d.y);
                    float3 skyWithCirrus = lerp(physSky + nightCelestial, cirrusCol, cirrusMask * horizCloudFade);
                    float3 composedVol = cloudRadiance * horizCloudFade + skyWithCirrus * lerp(1.0, cloudTrans, horizCloudFade);

                    // Sun disc peeks physically through cloud gaps!
                    composedVol += sunDiscRadiance * lerp(1.0, cloudTrans, horizCloudFade * 0.92);

                    // Subtle optional panorama grain mix (suppressed during Time-of-Day override so night stays pure!)
                    float pMix = _PanoramaBlend * (1.0 - todW * 0.85);
                    float3 blendedSky = lerp(composedVol, lerp(composedVol, legacyCol, pMix), step(0.01, rawLum));
                    physSky = lerp(physSky + nightCelestial + sunDiscRadiance, blendedSky, _VolCloudBlend);
                }
                else
                {
                    physSky += nightCelestial + sunDiscRadiance;
                }

                // --- 4. Seamless Below-Horizon Cloud Sea Mist Integration ---
                float horizonBlend = smoothstep(-0.025, 0.11, elev);
                float3 belowMist = lerp(lowerMistBase, horizLit * 0.96, smoothstep(-0.34, 0.04, elev));
                belowMist += sunCol * (pow(sunDot, 4.0) * 0.14 * smoothstep(-0.22, 0.02, elev) * sunVisScale);
                float3 finalPhys = lerp(belowMist, physSky, horizonBlend) * _Exposure;

                float physMix = lerp(_PhysAtmosBlend, 1.0, todW);
                float3 col = lerp(legacyCol, finalPhys, physMix);
                return half4(max(col, 0.0), 1.0);
            }
            ENDHLSL
        }
    }
}
