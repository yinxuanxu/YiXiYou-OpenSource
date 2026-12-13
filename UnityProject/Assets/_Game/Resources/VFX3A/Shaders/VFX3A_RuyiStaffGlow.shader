Shader "Custom/VFX3A/RuyiStaffGlow"
{
    Properties
    {
        _ShaftColor ("Stark Hammered Blackened-Iron Shaft", Color) = (0.068, 0.052, 0.048, 1.0)
        _GoldCapColor ("Worn Dark-Oxidized Antique Bronze", Color) = (0.50, 0.35, 0.14, 1.0)
        [HDR] _FireCrimson ("Surface Fissure Crimson-Orange", Color) = (2.15, 0.24, 0.018, 1.0)
        [HDR] _FireMolten ("Surface Fissure Molten Amber", Color) = (3.70, 1.15, 0.07, 1.0)
        [HDR] _FireCore ("Surface Fissure Incandescent White-Gold", Color) = (5.40, 4.10, 1.55, 1.0)
        _EnergyPulse ("Molten Seam Intensity", Range(0.0, 2.0)) = 1.18
        _FlowSpeed ("Surface Heat Flow Speed", Float) = 2.05
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry+4"
            "RenderType" = "Opaque"
        }

        Cull Back
        ZWrite On

        Pass
        {
            Name "RuyiStaffV12IsotropicMagmaYunleiwen"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShaftColor;
                half4 _GoldCapColor;
                half4 _FireCrimson;
                half4 _FireMolten;
                half4 _FireCore;
                float _EnergyPulse;
                float _FlowSpeed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                half4  color      : COLOR;
            };

            float Hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            // FIX #4: True 3D seamless cylindrical noise (ZERO cos(ang) polar mirror seam or pinching!)
            float Noise3D(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                float3 u = f * f * (3.0 - 2.0 * f);
                float n000 = Hash31(i + float3(0, 0, 0));
                float n100 = Hash31(i + float3(1, 0, 0));
                float n010 = Hash31(i + float3(0, 1, 0));
                float n110 = Hash31(i + float3(1, 1, 0));
                float n001 = Hash31(i + float3(0, 0, 1));
                float n101 = Hash31(i + float3(1, 0, 1));
                float n011 = Hash31(i + float3(0, 1, 1));
                float n111 = Hash31(i + float3(1, 1, 1));
                float nx00 = lerp(n000, n100, u.x);
                float nx10 = lerp(n010, n110, u.x);
                float nx01 = lerp(n001, n101, u.x);
                float nx11 = lerp(n011, n111, u.x);
                return lerp(lerp(nx00, nx10, u.y), lerp(nx01, nx11, u.y), u.z);
            }

            float FbmCyl3D(float3 p)
            {
                return 0.54 * Noise3D(p)
                     + 0.28 * Noise3D(p * 2.13 + float3(4.1, 7.3, 2.9))
                     + 0.18 * Noise3D(p * 4.29 + float3(9.2, 2.6, 6.4));
            }

            float SegDist2D(float2 p, float2 a, float2 b)
            {
                float2 pa = p - a;
                float2 ba = b - a;
                float h = saturate(dot(pa, ba) / max(dot(ba, ba), 1e-6));
                return length(pa - ba * h);
            }

            // TRUE CONTINUOUS INTERLOCKING CHINESE YUNLEIWEN (云雷纹 / 商周青铜连续回纹 — KILLS waffle-iron squares 100%!)
            float EvalInterlockingYunleiwen(float ang, float v, out float cavityMask)
            {
                float endDist = min(v, 1.0 - v);
                float e = saturate(endDist / 0.135);
                float ring1 = exp(-pow((e - 0.10) / 0.018, 2.0));
                float ring2 = exp(-pow((e - 0.27) / 0.020, 2.0));
                float ring3 = exp(-pow((e - 0.76) / 0.020, 2.0));
                float ring4 = exp(-pow((e - 0.94) / 0.018, 2.0));
                float rings = saturate(ring1 + ring2 + ring3 + ring4);

                float collarGroove = saturate(exp(-pow((e - 0.22) / 0.012, 2.0)) + exp(-pow((e - 0.81) / 0.012, 2.0)));
                float inBand = smoothstep(0.29, 0.33, e) * (1.0 - smoothstep(0.69, 0.74, e));

                // Tile 12 continuous interlocking Shang-Zhou bronze meander spiral units seamlessly around 2*PI!
                float uRep = frac(ang * (12.0 / 6.2831853));
                float vBand = saturate((e - 0.30) / 0.42);
                float rowId = floor(vBand * 2.0);
                float vRep = frac(vBand * 2.0);
                // Alternate row mirror & half-phase interlocking offset!
                float uM = rowId > 0.5 ? frac(1.0 - uRep + 0.5) : uRep;
                float2 q = float2(uM, vRep);

                // Continuous connected Yunleiwen spiral path: enters left -> climbs -> spirals inward -> bridges right!
                float d = 1.0;
                d = min(d, SegDist2D(q, float2(0.00, 0.16), float2(0.84, 0.16)));
                d = min(d, SegDist2D(q, float2(0.84, 0.16), float2(0.84, 0.84)));
                d = min(d, SegDist2D(q, float2(0.84, 0.84), float2(0.18, 0.84)));
                d = min(d, SegDist2D(q, float2(0.18, 0.84), float2(0.18, 0.38)));
                d = min(d, SegDist2D(q, float2(0.18, 0.38), float2(0.62, 0.38)));
                d = min(d, SegDist2D(q, float2(0.62, 0.38), float2(0.62, 0.64)));
                d = min(d, SegDist2D(q, float2(0.62, 0.64), float2(0.40, 0.64)));
                d = min(d, SegDist2D(q, float2(0.84, 0.16), float2(1.00, 0.16)));

                // Recessed carved channel between raised continuous Yunleiwen bronze ridges!
                float raisedRidge = (1.0 - smoothstep(0.055, 0.095, d)) * inBand;
                float carvedGroove = (1.0 - raisedRidge) * inBand;

                cavityMask = saturate(carvedGroove * 0.90 + collarGroove * 0.42);
                return saturate(0.56 + rings * 0.44 + raisedRidge * 0.32 - carvedGroove * 0.48 - collarGroove * 0.44);
            }

            half3 EvalBlackbody(float m)
            {
                half3 c = half3(0, 0, 0);
                c = lerp(c, _FireCrimson.rgb, smoothstep(0.32, 0.54, m));
                c = lerp(c, _FireMolten.rgb,  smoothstep(0.54, 0.78, m));
                c = lerp(c, _FireCore.rgb,    smoothstep(0.82, 0.97, m));
                return c * smoothstep(0.28, 0.40, m);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs vPos = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs vNrm = GetVertexNormalInputs(IN.normalOS);
                OUT.positionCS = vPos.positionCS;
                OUT.positionWS = vPos.positionWS;
                OUT.normalWS = normalize(vNrm.normalWS);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 nWS = normalize(IN.normalWS);
                float3 vWS = normalize(GetWorldSpaceViewDir(IN.positionWS));
                Light mainLight = GetMainLight();
                float3 lDir = dot(mainLight.direction, mainLight.direction) > 1e-4
                    ? normalize(mainLight.direction)
                    : normalize(float3(0.48, 0.66, 0.58));

                half isGold = saturate(IN.color.r);
                float ang = IN.uv.x * 6.2831853;
                float3 cylDir = float3(cos(ang), sin(ang), 0.0);

                // Seamless 3D cylindrical hammered blackened-iron pitting + true interlocking Yunleiwen antique bronze relief!
                float ironPit = FbmCyl3D(float3(cylDir.xy * 4.5, IN.uv.y * 44.0));
                float microWear = Noise3D(float3(cylDir.xy * 11.0, IN.uv.y * 88.0));
                float cavityMask;
                float goldHeight = EvalInterlockingYunleiwen(ang, IN.uv.y, cavityMask);
                float surfH = lerp(ironPit * 0.42 + microWear * 0.14, goldHeight + (microWear - 0.5) * 0.08, isGold);

                // FIX #5: Exact Mikkelsen surface-gradient Jacobian determinant (distance-invariant physical normal bump!)
                float3 dPdx = ddx(IN.positionWS);
                float3 dPdy = ddy(IN.positionWS);
                float dHdx = ddx(surfH);
                float dHdy = ddy(surfH);
                float3 r1 = cross(dPdy, nWS);
                float3 r2 = cross(nWS, dPdx);
                float det = dot(dPdx, r1);
                float3 surfGrad = sign(det) * (dHdx * r1 + dHdy * r2);
                // FIX #5: Physically scaled Mikkelsen bump height (0.008m iron pitting / 0.014m carved Yunleiwen bevels — ZERO 25x grazing aliasing!)
                float bumpScale = lerp(0.008, 0.014, isGold);
                float3 bumpedN = normalize(max(abs(det), 1e-6) * nWS - surfGrad * bumpScale);

                // Deep dark oxidized charcoal-bronze soot patina inside carved Yunleiwen recesses + gleaming forged bronze specular collars!
                half bronzeAO = lerp(0.07, 1.06, smoothstep(0.22, 0.78, goldHeight));
                half3 ironAlbedo = _ShaftColor.rgb * (0.56 + 0.66 * ironPit);
                half3 goldAlbedo = _GoldCapColor.rgb * bronzeAO * (0.68 + 0.42 * microWear);
                half3 albedo = lerp(ironAlbedo, goldAlbedo, isGold);

                half ndotl = saturate(dot(bumpedN, lDir));
                half3 hVec = normalize(lDir + vWS);
                half smoothness = lerp(0.46 + ironPit * 0.26, lerp(0.12, 0.86, smoothstep(0.24, 0.74, goldHeight)), isGold);
                half specPow = lerp(18.0, 165.0, smoothness);
                half spec = pow(saturate(dot(bumpedN, hVec)), specPow) * lerp(0.54, 2.05, isGold) * smoothness;
                half3 specTint = lerp(half3(0.62, 0.68, 0.78), half3(1.18, 0.90, 0.44), isGold);

                // Restrained localized fiery grazing bounce (preserves stark hammered blackened-iron — ZERO smooth orange ribbon!)
                float t = _Time.y * _FlowSpeed;
                float flicker = 0.78 + 0.22 * sin(t * 9.5 + IN.uv.y * 18.0) * cos(t * 5.2 + ang * 2.0);
                half fresnel = pow(1.0 - saturate(dot(bumpedN, vWS)), 3.2);
                float fireLickPatch = smoothstep(0.44, 0.86, FbmCyl3D(float3(cylDir.xy * 1.8, IN.uv.y * 7.5 - t * 0.65)));
                half3 fireBounceRim = half3(1.42, 0.42, 0.028) * ((fresnel * 0.62 + (1.0 - ndotl) * 0.12) * flicker * (0.30 + 0.70 * fireLickPatch) * (0.40 + 0.60 * smoothness));
                half3 coolKeyRim = half3(0.18, 0.24, 0.34) * pow(1.0 - saturate(dot(bumpedN, vWS)), 4.6) * (1.0 - isGold);

                half3 ambient = max(SampleSH(bumpedN) * 0.44, half3(0.09, 0.10, 0.13));
                half3 litPBR = albedo * (mainLight.color * ndotl * 0.94 + ambient) + specTint * mainLight.color * spec + fireBounceRim + coolKeyRim;

                // Strictly localized scorching cracks where roaring fire licks across the dark iron & oxidized Yunleiwen bronze!
                float endOnlyMask = 1.0 - smoothstep(0.13, 0.17, min(IN.uv.y, 1.0 - IN.uv.y));
                float heatSpot = smoothstep(0.54, 0.88, FbmCyl3D(float3(cylDir.xy * 2.2, IN.uv.y * 10.5 - t * 0.62)));
                float ferruleGlow = isGold * endOnlyMask * cavityMask * heatSpot * flicker * 0.72;
                float gripGlow = isGold * (1.0 - endOnlyMask) * 0.10 * heatSpot;

                // V12: Isotropic cylindrical volcanic fracture coordinates (cylDir.xy*0.95, uv.y*28.0 — kills 3:1 vertical wood-bark stretch!)
                // + raised magmaPatch threshold preserving ~60% stark hammered blackened-iron negative space (ref_pili Col 5-6!)
                float3 crackP1 = float3(cylDir.xy * 0.95, IN.uv.y * 28.0 - t * 0.36);
                float3 crackW  = float3(
                    FbmCyl3D(crackP1 + float3(1.4, 5.1, 2.2)),
                    FbmCyl3D(crackP1 + float3(6.8, 2.4, 7.5)),
                    FbmCyl3D(crackP1 + float3(3.2, 8.3, 1.8))
                ) - 0.5;
                float r1v = abs(FbmCyl3D(crackP1 * 1.35 + crackW * 2.15) - 0.50);
                float r2v = abs(FbmCyl3D(crackP1 * 2.65 - crackW * 1.65 + float3(4.1, 2.7, 9.3)) - 0.50);
                float fw1 = max(fwidth(r1v) * 1.15, 0.004);
                float fw2 = max(fwidth(r2v) * 1.15, 0.004);
                float crackCore1 = 1.0 - smoothstep(0.012, 0.032 + fw1, r1v);
                float crackHalo1 = 1.0 - smoothstep(0.022, 0.072 + fw1, r1v);
                float crackCore2 = 1.0 - smoothstep(0.010, 0.028 + fw2, r2v);
                float magmaPatch = smoothstep(0.46, 0.84, FbmCyl3D(float3(cylDir.xy * 1.35, IN.uv.y * 14.0 - t * 0.45)));
                float ironFissures = (1.0 - isGold) * saturate(crackCore1 * 1.02 + crackHalo1 * 0.38 + crackCore2 * 0.72) * (0.14 + 0.86 * magmaPatch);

                float baseImpactGlow = (1.0 - smoothstep(0.0, 0.09, IN.uv.y)) * cavityMask * heatSpot * 0.30;
                float fireMask = saturate((ferruleGlow * 0.82 + gripGlow + ironFissures * 0.96 + baseImpactGlow) * (0.85 + 0.15 * flicker));
                half3 emissive = EvalBlackbody(fireMask) * _EnergyPulse;
                return half4(litPBR + emissive, 1.0);
            }
            ENDHLSL
        }

        // V15.1 FIX: SRP-Batcher-compatible DepthOnly pass so opaque Ruyi Staff populates _CameraDepthTexture
        // under NineHeaven_URP_Renderer's SSAO DepthPrepass (prevents NH_URP_VolumetricAtmosphere distant fog bleed!).
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthOnlyVert
            #pragma fragment DepthOnlyFrag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShaftColor;
                half4 _GoldCapColor;
                half4 _FireCrimson;
                half4 _FireMolten;
                half4 _FireCore;
                float _EnergyPulse;
                float _FlowSpeed;
            CBUFFER_END

            struct DepthAttributes
            {
                float4 positionOS : POSITION;
            };

            struct DepthVaryings
            {
                float4 positionCS : SV_POSITION;
            };

            DepthVaryings DepthOnlyVert(DepthAttributes IN)
            {
                DepthVaryings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                return OUT;
            }

            half DepthOnlyFrag(DepthVaryings IN) : SV_Target
            {
                return IN.positionCS.z;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
