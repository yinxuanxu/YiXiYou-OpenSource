Shader "Custom/VFX3A/StaffSpinVortex"
{
    Properties
    {
        _AirMistColor ("Gossamer Silky Silver-White Air Veil", Color) = (0.93, 0.96, 0.99, 1.0)
        [HDR] _ShearCrestColor ("Razor Leading Supersonic Air-Cut Crescent", Color) = (1.68, 1.72, 1.78, 1.0)
        [HDR] _StaffGhostColor ("Worn Antique-Bronze Rigid Tip Fan", Color) = (0.92, 0.74, 0.42, 1.0)
        _AirShadowColor ("Cool Aerodynamic Compression Shadow", Color) = (0.16, 0.22, 0.30, 1.0)
        _SpinSpeed ("Polar Spin Rad/s", Float) = 28.0
        _PhaseOffset ("Layer Phase Offset (rad)", Float) = 0.0
        _Opacity ("Master Gossamer Opacity", Range(0.0, 1.5)) = 0.44
        _RefractStrength ("Subtle High-Freq Aerodynamic Wind Shimmer", Range(0.0, 0.04)) = 0.012
        _SoftDepth ("Soft Scene Depth Fade (m)", Range(0.05, 2.0)) = 0.36
        _LayerMode ("0=Primary 2-Blade Barrier + Refraction, 1=Outer Alpha Whip (No Overwrite)", Float) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent+12"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off
        ZTest LEqual

        Pass
        {
            Name "StaffSpinV13TipLockedSupersonic"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _AirMistColor;
                half4 _ShearCrestColor;
                half4 _StaffGhostColor;
                half4 _AirShadowColor;
                float _SpinSpeed;
                float _PhaseOffset;
                float _Opacity;
                float _RefractStrength;
                float _SoftDepth;
                float _LayerMode;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float4 screenPos  : TEXCOORD1;
                float  viewDepth  : TEXCOORD2;
                half4  color      : COLOR;
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise2D(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(Hash21(i), Hash21(i + float2(1, 0)), u.x),
                    lerp(Hash21(i + float2(0, 1)), Hash21(i + float2(1, 1)), u.x),
                    u.y);
            }

            // V10 TRUE HIGH-RPM POLAR VELOCITY-STRETCHED SUPERSONIC STREAMLINES (radial freq 7x angular freq — ZERO slow drifting steam, ZERO lathe grooves!)
            float SupersonicPolarShear(float wakeTheta, float r)
            {
                float2 c1 = float2(cos(wakeTheta), sin(wakeTheta));
                float2 c2 = float2(cos(wakeTheta * 2.0), sin(wakeTheta * 2.0));
                float warp = (Noise2D(c1 * 1.4 + float2(r * 4.5, 1.7)) - 0.5) * 0.10;
                float rw = r + warp;
                // High-RPM tangential filaments stretched tightly along circular trajectory with organic turbulent curl breakup
                float fine1 = Noise2D(c1 * 1.65 + float2(rw * 15.0, 2.3));
                float fine2 = Noise2D(c2 * 2.40 + float2(rw * 32.0, 6.8));
                float turb  = Noise2D(c1 * 3.10 + float2(rw * 9.5, 11.2));
                return saturate(fine1 * 0.46 + fine2 * 0.34 + turb * 0.20);
            }

            // 2-Blade 180-deg phase-locked wake with cohesive ~170-deg interlocking gossamer barrier persistence (ref_gunhua 棍花1/棍花2!)
            float BladeWake(float relTheta, float decayExp)
            {
                float u = frac(relTheta * 0.31830988);
                float leadCut = 1.0 - smoothstep(0.94, 1.0, u);
                return pow(u, decayExp) * leadCut;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 pos = IN.positionOS.xyz;
                float2 p = IN.uv * 2.0 - 1.0;
                float r = length(p);
                float ang = atan2(p.y, p.x);
                pos.z += sin(ang * 2.0 - _Time.y * 16.0) * 0.042 * smoothstep(0.35, 0.96, r);

                VertexPositionInputs vPos = GetVertexPositionInputs(pos);
                OUT.positionCS = vPos.positionCS;
                OUT.uv = IN.uv;
                OUT.screenPos = ComputeScreenPos(vPos.positionCS);
                OUT.viewDepth = -TransformWorldToView(vPos.positionWS).z;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 p = IN.uv * 2.0 - 1.0;
                float r = length(p);
                if (r > 0.99 || r < 0.10) discard;

                float ang = atan2(p.y, p.x);
                // V12: Both Layer 0 and Layer 1 stay strictly phase-locked at _SpinSpeed (ZERO angular drift!), differentiated by _PhaseOffset!
                float spinAngle = _Time.y * _SpinSpeed + _PhaseOffset;

                // Strictly un-spiraled rigidTheta for metallic iron shaft & antique-bronze tips!
                float rigidTheta = ang - spinAngle;
                float wakeTheta  = rigidTheta + log(max(r, 0.14)) * 0.38;

                float quadGuard = 1.0 - smoothstep(0.87, 0.990, r);
                float shear = SupersonicPolarShear(wakeTheta, r);
                float rW = r + (shear - 0.5) * (_LayerMode > 0.5 ? 0.12 : 0.075);

                // V13: Lock primary supersonic air-cut crescent & razor-thin hairline directly onto exact physical staff tip trajectory (r = 0.80!)
                // + filled inner velocity-swept air-streak core (r = 0.22..0.72) + legible rigid shaft/tip motion-blur fan!
                float2 gustDir = float2(cos(wakeTheta), sin(wakeTheta));
                float gustField = Noise2D(gustDir * 1.95 + float2(r * 2.6, 3.4));
                float gustGap = smoothstep(0.18, 0.68, gustField);
                // V15.1 FIX: Integer harmonic (2.0 instead of 1.5) guarantees strict 2*PI periodicity with ZERO +-PI branch-cut seam!
                float peelNoise = Noise2D(float2(cos(wakeTheta * 2.0), sin(wakeTheta * 2.0)) * 2.4 + float2(r * 7.5, 9.1));

                float razorCut     = BladeWake(wakeTheta, 1.85) * exp(-pow((rW - 0.80) / 0.017, 2.0)) * (0.58 + 0.62 * shear) * quadGuard;
                float leadArcOuter = BladeWake(wakeTheta, 1.15) * exp(-pow((rW - 0.80) / 0.044, 2.0)) * (0.48 + 0.72 * shear) * (0.36 + 0.64 * gustGap) * quadGuard;
                float leadArcInner = BladeWake(wakeTheta + 0.22, 1.25) * exp(-pow((rW - 0.60) / 0.082, 2.0)) * smoothstep(0.22, 0.80, shear) * (0.45 + 0.55 * gustGap) * quadGuard;
                float innerWisps   = (0.32 + 0.68 * BladeWake(wakeTheta - 0.30, 0.78)) * exp(-pow((rW - 0.40) / 0.19, 2.0)) * smoothstep(0.24, 0.82, shear) * smoothstep(0.15, 0.28, r) * 0.56;
                float barrierVeil  = (0.30 + 0.70 * BladeWake(wakeTheta, 0.54)) * exp(-pow((rW - 0.62) / 0.27, 2.0)) * smoothstep(0.20, 0.82, shear) * (0.38 + 0.62 * gustGap) * quadGuard;
                float outerWhip    = BladeWake(wakeTheta + 0.44, 1.55) * exp(-pow((rW - (0.87 + (peelNoise - 0.5) * 0.08)) / 0.034, 2.0)) * smoothstep(0.38, 0.86, shear) * smoothstep(0.30, 0.78, peelNoise) * quadGuard;

                // Crisp rigid motion-blur fan hugging exact staff tips (r = 0.78) + strong dark forged-iron shaft sweep (r = 0.14..0.72)!
                float tipWedgeFan = BladeWake(rigidTheta, 2.7) * exp(-pow((r - 0.78) / 0.062, 2.0)) * (_LayerMode > 0.5 ? 0.0 : 0.96);
                float shaftFan    = BladeWake(rigidTheta, 2.9) * smoothstep(0.12, 0.22, r) * (1.0 - smoothstep(0.66, 0.76, r)) * (_LayerMode > 0.5 ? 0.0 : 0.96);

                half3 col = lerp(_AirShadowColor.rgb, _AirMistColor.rgb, saturate(0.44 + 0.56 * shear));
                col = lerp(col, _ShearCrestColor.rgb, saturate(razorCut * 1.65 + leadArcOuter * 1.35 + leadArcInner * 0.90 + outerWhip * 0.88 + innerWisps * 0.62));
                col = lerp(col, _StaffGhostColor.rgb, saturate(tipWedgeFan * 0.88));
                col = lerp(col, half3(0.13, 0.12, 0.115), saturate(shaftFan * 0.88));

                float2 screenUV = IN.screenPos.xy / max(IN.screenPos.w, 1e-4);
                float sceneRawDepth = SampleSceneDepth(screenUV);
                float sceneEyeDepth = LinearEyeDepth(sceneRawDepth, _ZBufferParams);
                float depthFade = saturate((sceneEyeDepth - IN.viewDepth) / max(_SoftDepth, 0.05));

                float layerGain = _LayerMode > 0.5 ? 0.42 : 1.0;
                half sheerAlpha = saturate((barrierVeil * 0.30 + razorCut * 0.68 + leadArcOuter * 0.54 + leadArcInner * 0.40 + innerWisps * 0.38 + outerWhip * 0.36 + tipWedgeFan * 0.58 + shaftFan * 0.64)
                                         * layerGain * _Opacity * depthFade * IN.color.a);

                // Secondary layer (_LayerMode > 0.5) uses pure alpha blending so it NEVER samples _CameraOpaqueTexture and NEVER overwrites/erases Layer 0!
                if (_LayerMode > 0.5)
                {
                    return half4(col * IN.color.rgb, sheerAlpha);
                }

                // Primary layer (_LayerMode < 0.5): DX11/Vulkan/Metal/GL exact screen-projected tangential refraction + un-squared premix!
                float3 tanOS = normalize(float3(-p.y, p.x, 0.0));
                float3 tanVS = mul((float3x3)UNITY_MATRIX_MV, tanOS);
                float4 tanCS = mul(UNITY_MATRIX_P, float4(tanVS.x, tanVS.y, 0.0, 0.0));
                float2 screenTan = normalize(float2(tanCS.x, tanCS.y * _ProjectionParams.x) + float2(1e-5, 0.0));
                float refrMask = saturate(barrierVeil * 1.05 + leadArcOuter * 1.35 + leadArcInner * 0.90) * quadGuard;
                float2 refrUV = saturate(screenUV + screenTan * (_RefractStrength * refrMask * (0.60 + 0.55 * shear)));
                half3 refrBg = SampleSceneColor(refrUV);

                half outAlpha = saturate(max(sheerAlpha, smoothstep(0.0, 0.14, refrMask) * depthFade * IN.color.a));
                half blendT = sheerAlpha / max(outAlpha, 1e-4);
                half3 outCol = lerp(refrBg, col * IN.color.rgb, blendT);
                return half4(outCol, outAlpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
