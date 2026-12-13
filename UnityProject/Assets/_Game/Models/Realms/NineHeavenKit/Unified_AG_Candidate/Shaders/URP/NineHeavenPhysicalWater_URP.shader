Shader "Zaomeng/NineHeaven/PhysicalWater_URP"
{
    Properties
    {
        _DeepColor ("Deep Water Tint", Color) = (0.04, 0.16, 0.20, 1)
        _ShallowColor ("Shallow Crystal Jade Tint", Color) = (0.14, 0.44, 0.42, 1)
        _FoamColor ("Shore and Splash Foam Color", Color) = (0.90, 0.95, 0.98, 1)
        _DepthFade ("Water Depth Absorption", Range(0.2, 6.0)) = 2.2
        _FoamDepth ("Contact Foam Width", Range(0.05, 1.5)) = 0.48
        _RefractionStrength ("Underwater Refraction", Range(0.0, 0.06)) = 0.024
        _RippleStrength ("Wave Normal Relief", Range(0.3, 4.0)) = 2.1
        _FlowSpeed ("Flow Speed", Range(0.1, 2.5)) = 0.85
        _RainRippleStrength ("Concentric Raindrop Ring Strength", Range(0.0, 2.0)) = 0.0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        ZWrite On
        ZTest LEqual
        Blend Off
        Cull Back

        Pass
        {
            Name "NineHeavenPhysicalWater"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _DeepColor;
                float4 _ShallowColor;
                float4 _FoamColor;
                float _DepthFade;
                float _FoamDepth;
                float _RefractionStrength;
                float _RippleStrength;
                float _FlowSpeed;
                float _RainRippleStrength;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 posWS      : TEXCOORD0;
                float4 screenPos  : TEXCOORD1;
                float  fogFactor  : TEXCOORD2;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 pOS = IN.positionOS.xyz;
                float3 pWS0 = TransformObjectToWorld(pOS);
                pOS.y += sin(pWS0.x * 1.1 + _Time.y * 1.4 + pWS0.z * 0.7) * 0.018;
                VertexPositionInputs vp = GetVertexPositionInputs(pOS);
                OUT.positionCS = vp.positionCS;
                OUT.posWS = vp.positionWS;
                OUT.screenPos = ComputeScreenPos(vp.positionCS);
                OUT.fogFactor = ComputeFogFactor(vp.positionCS.z);
                return OUT;
            }

            float hash21(float2 p) { p = frac(p * float2(127.1, 311.7)); p += dot(p, p.yx + 34.5); return frac(p.x * p.y); }
            float noise2(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash21(i), hash21(i + float2(1, 0)), f.x),
                            lerp(hash21(i + float2(0, 1)), hash21(i + float2(1, 1)), f.x), f.y);
            }
            float waveHeight(float2 p, float t)
            {
                float s = t * max(0.15, _FlowSpeed);
                // Non-orthogonal rotated octaves eliminate ALL axis-aligned checkerboard artifacts at grazing angles!
                float2 p1 = float2(p.x * 0.857 - p.y * 0.515, p.x * 0.515 + p.y * 0.857);
                float2 p2 = float2(p.x * 0.292 - p.y * 0.956, p.x * 0.956 + p.y * 0.292);
                float2 p3 = float2(p.x * 0.743 + p.y * 0.669, -p.x * 0.669 + p.y * 0.743);
                return noise2(p1 * 0.85 + float2(s * 0.65, -s * 0.35)) * 0.45
                     + noise2(p2 * 2.15 + float2(-s * 1.05, s * 0.55)) * 0.35
                     + noise2(p3 * 5.20 + float2(s * 1.45, s * 0.80)) * 0.20;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 p = IN.posWS.xz;
                float t = _Time.y;
                float eps = 0.07;
                float h0 = waveHeight(p, t);
                float hx = waveHeight(p + float2(eps, 0), t);
                float hz = waveHeight(p + float2(0, eps), t);
                float3 N = normalize(float3((h0 - hx) * _RippleStrength * 3.8, 1.0, (h0 - hz) * _RippleStrength * 3.8));
                if (_RainRippleStrength > 0.01)
                {
                    // Dual-rotated concentric storm raindrop ripples with smooth cell-edge fade (ZERO square grid seams!)
                    float2 rUV = p * 1.85;
                    float2 rCell = floor(rUV);
                    float2 rLoc = frac(rUV) - 0.5;
                    float seed = hash21(rCell);
                    float rt = frac(t * (0.95 + seed * 0.65) + seed * 11.7);
                    float2 ctr = float2(hash21(rCell + 3.1), hash21(rCell + 9.7)) - 0.5;
                    float2 dv = rLoc - ctr * 0.35;
                    float distR = length(dv);
                    float edgeFade = smoothstep(0.48, 0.24, length(rLoc));
                    float ring = sin((distR - rt * 0.44) * 52.0) * exp(-abs(distR - rt * 0.44) * 16.0) * (1.0 - rt) * smoothstep(0.0, 0.06, rt) * edgeFade;
                    float2 rg = (distR > 1e-4) ? (dv / distR) * (ring * 0.42 * _RainRippleStrength) : float2(0, 0);
                    N = normalize(N + float3(rg.x, 0.0, rg.y));
                }

                float3 dNdx = ddx(N);
                float3 dNdy = ddy(N);
                float rough = sqrt(saturate(0.04 * 0.04 + min(0.22, (dot(dNdx, dNdx) + dot(dNdy, dNdy)) * 1.1)));

                float3 V = normalize(GetCameraPositionWS() - IN.posWS);
                float NdotV = saturate(dot(N, V));
                float fresnel = saturate(0.03 + 0.97 * pow(1.0 - NdotV, 4.2));

                float2 screenUV = IN.screenPos.xy / max(IN.screenPos.w, 1e-5);
                float sceneEyeZ = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float waterEyeZ = IN.screenPos.w;
                float waterDepth = max(0.0, sceneEyeZ - waterEyeZ);

                float2 refrUV = clamp(screenUV + N.xz * (_RefractionStrength * saturate(waterDepth)), float2(0.002, 0.002), float2(0.998, 0.998));
                if (LinearEyeDepth(SampleSceneDepth(refrUV), _ZBufferParams) < waterEyeZ) refrUV = screenUV;
                float3 underCol = SampleSceneColor(refrUV);

                float depthT = max(0.46, 1.0 - exp(-waterDepth / max(0.15, _DepthFade)));
                float caustic = pow(saturate(noise2(p * 3.2 - t * 0.5) * noise2(p * 4.4 + t * 0.4)), 2.2) * (1.0 - depthT * 0.65);
                float3 waterBody = lerp(_ShallowColor.rgb, _DeepColor.rgb, saturate(depthT));
                // V38.8 FIX: Rich translucent optical water depth even in shallow carved basins (ZERO solid-white disc in T7, ZERO flat grey concrete disc in T6!)
                float3 refracted = lerp(underCol * lerp(float3(0.48, 0.72, 0.68), float3(0.14, 0.28, 0.32), depthT) + _ShallowColor.rgb * caustic * 0.95, waterBody, saturate(0.56 + depthT * 0.40));

                float foamN = noise2(p * 4.2 - float2(t * 0.45, 0)) * 0.65 + noise2(p * 11.0 + float2(0, t * 0.35)) * 0.35;
                float depthFoam = (1.0 - smoothstep(0.005, max(0.025, _FoamDepth), waterDepth)) * smoothstep(0.56, 0.88, foamN) * step(0.015, _FoamDepth);

                float3 reflDir = reflect(-V, N);
                float3 probeRefl = GlossyEnvironmentReflection(reflDir, IN.posWS, rough, 1.0);
                float probeLum = dot(probeRefl, float3(0.299, 0.587, 0.114));
                float stormDamp = lerp(0.82, 0.36, saturate(_RainRippleStrength));
                float3 envRefl = lerp(SampleSH(reflDir) * 0.75, probeRefl * 0.98, smoothstep(0.01, 0.05, probeLum)) * stormDamp;

                Light mainL = GetMainLight();
                float3 sunChroma = mainL.color / max(1.0, max(mainL.color.r, max(mainL.color.g, mainL.color.b)));
                float3 H = normalize(mainL.direction + V);
                float spec = pow(saturate(dot(N, H)), lerp(280.0, 36.0, rough)) * 1.45;
                // Wave-slope specular sheen makes ripples immediately legible from both vista & macro angles
                float rippleGlint = pow(saturate(length(N.xz) * 1.65), 1.6) * (0.26 + 0.42 * saturate(_RainRippleStrength));

                float3 col = lerp(refracted, envRefl, saturate(0.06 + fresnel * 0.64));
                col = lerp(col, _FoamColor.rgb, saturate(depthFoam * 0.48));
                col += sunChroma * spec + lerp(_ShallowColor.rgb * 1.8, _FoamColor.rgb, 0.55) * rippleGlint;
                col = MixFog(col, IN.fogFactor);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
