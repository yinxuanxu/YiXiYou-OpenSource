Shader "Zaomeng/Underworld/NaiRiver_URP"
{
    Properties
    {
        _Color ("Deep Abyssal Styx Water", Color) = (0.006, 0.016, 0.024, 1)
        _ShallowColor ("Shallow Submerged Jade Tint", Color) = (0.028, 0.092, 0.105, 1)
        _MistColor ("Spectral Surface Mist", Color) = (0.07, 0.19, 0.24, 1)
        _FoamColor ("Shoreline and Pier Contact Foam", Color) = (0.44, 0.58, 0.62, 1)
        _LanternTint ("Lantern Water Shimmer", Color) = (1.0, 0.56, 0.20, 1)
        _RiverCenter ("Channel Center Z", Float) = -196.1
        _HalfWidth ("Channel Half Width", Float) = 11.0
        _DepthFade ("Beer Lambert Depth Scale", Range(0.2, 6.0)) = 2.4
        _FoamDepth ("Shore Contact Foam Depth", Range(0.05, 1.8)) = 0.58
        _RefractionStrength ("Underwater Refraction", Range(0.0, 0.06)) = 0.018
        _RippleStrength ("Wave Normal Relief", Range(0.2, 2.5)) = 0.92
        _FlowSpeed ("River Flow Speed", Range(0.1, 2.5)) = 0.58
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
            Name "NaiRiverPhysicalURP"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float4 _ShallowColor;
                float4 _MistColor;
                float4 _FoamColor;
                float4 _LanternTint;
                float _RiverCenter;
                float _HalfWidth;
                float _DepthFade;
                float _FoamDepth;
                float _RefractionStrength;
                float _RippleStrength;
                float _FlowSpeed;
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
                pOS.y += sin(pWS0.x * 0.9 - _Time.y * 0.95 + pWS0.z * 0.35) * 0.016;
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

            // V38.2 6-Octave Fine Natural Flowing River Wave Spectrum (ZERO large glossy sine blobs!)
            float waveHeight(float2 p, float t)
            {
                float s = t * max(0.15, _FlowSpeed);
                // Domain warp breaks up grid artifacts completely
                float2 warp = float2(noise2(p * 0.45 - float2(s * 0.35, 0)), noise2(p * 0.45 + float2(4.2, s * 0.25))) - 0.5;
                float2 q = p + warp * 0.65;
                float h = 0.0;
                h += noise2(q * float2(0.85, 1.45) - float2(s * 0.72, s * 0.14)) * 0.30;
                h += noise2(q * float2(2.10, 3.40) + float2(-s * 1.10, s * 0.35)) * 0.26;
                h += noise2(q * float2(4.60, 7.20) - float2(s * 1.55, -s * 0.48)) * 0.20;
                h += noise2(q * float2(9.40, 13.8) + float2(-s * 2.15, s * 0.75)) * 0.14;
                h += noise2(q * float2(18.5, 24.0) - float2(s * 2.80, 0.0)) * 0.10;
                return h;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 p = IN.posWS.xz;
                float t = _Time.y;
                float eps = 0.038;
                float h0 = waveHeight(p, t);
                float hx = waveHeight(p + float2(eps, 0), t);
                float hz = waveHeight(p + float2(0, eps), t);
                // Crisp fine realistic ripple normal visible at both vista (Shot 01) and macro (Shot 19) distances!
                float3 N = normalize(float3((h0 - hx) * _RippleStrength * 4.4, 1.0, (h0 - hz) * _RippleStrength * 4.4));

                float3 dNdx = ddx(N);
                float3 dNdy = ddy(N);
                float nVar = saturate(dot(dNdx, dNdx) + dot(dNdy, dNdy));
                float rough = sqrt(saturate(0.085 * 0.085 + min(0.30, nVar * 1.4)));

                float3 V = normalize(GetCameraPositionWS() - IN.posWS);
                float NdotV = saturate(dot(N, V));
                float fresnel = saturate(0.025 + 0.975 * pow(1.0 - NdotV, 4.4));

                // 1. Depth-based Beer-Lambert absorption & crisp underwater refraction
                float2 screenUV = IN.screenPos.xy / max(IN.screenPos.w, 1e-5);
                float sceneEyeZ = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float waterEyeZ = IN.screenPos.w;
                float waterDepth = max(0.0, sceneEyeZ - waterEyeZ);

                float2 refrUV = clamp(screenUV + N.xz * (_RefractionStrength * saturate(waterDepth * 0.75)), float2(0.002, 0.002), float2(0.998, 0.998));
                if (LinearEyeDepth(SampleSceneDepth(refrUV), _ZBufferParams) < waterEyeZ) refrUV = screenUV;
                float3 underCol = SampleSceneColor(refrUV);

                float depthT = 1.0 - exp(-waterDepth / max(0.18, _DepthFade));
                float3 waterBody = lerp(_ShallowColor.rgb, _Color.rgb, saturate(depthT));
                float caustic = pow(saturate(noise2(p * 4.5 - float2(t * 0.65, 0)) * noise2(p * 6.2 + float2(0, t * 0.52))), 2.6) * (1.0 - depthT);
                float3 refractedWater = lerp(underCol * lerp(float3(0.45, 0.72, 0.74), float3(0.12, 0.22, 0.26), depthT) + _ShallowColor.rgb * caustic * 0.55, waterBody, saturate(0.32 + depthT * 0.68));

                // 2. Crisp Organic Pier & Shoreline Contact Foam Meniscus (visible at foreground pier base, eroded naturally!)
                float f1 = noise2(p * 3.8 - float2(t * 0.55, 0));
                float f2 = noise2(p * 10.5 + float2(t * 0.35, -t * 0.42));
                float f3 = noise2(p * 21.0 - float2(t * 0.72, t * 0.30));
                float foamNoise = f1 * 0.40 + f2 * 0.36 + f3 * 0.24;
                float depthBand = 1.0 - smoothstep(0.01, max(0.14, _FoamDepth * 0.65), waterDepth);
                // Eroded natural lacy eddies (eliminates solid jagged white shoreline stripe on steep banks in Shot 01!)
                float shoreLace = smoothstep(0.56, 0.86, foamNoise + depthBand * 0.24) * depthBand;
                float meniscus = (1.0 - smoothstep(0.0, 0.10, waterDepth)) * smoothstep(0.52, 0.85, f2 * 0.55 + f3 * 0.45);
                float totalFoam = saturate(shoreLace * 0.52 + meniscus * 0.42);

                // 3. Real Baked HDR Cavern Reflection Probe + Distant Grazing Ripple Shimmer (never flat matte navy in Shot 01!)
                float3 reflDir = reflect(-V, N);
                float3 probeRefl = GlossyEnvironmentReflection(reflDir, IN.posWS, rough * 0.58, 1.0);
                float probeLum = dot(probeRefl, float3(0.299, 0.587, 0.114));
                float3 fallbackRefl = lerp(_Color.rgb * 1.8, _MistColor.rgb * 1.05, saturate(reflDir.y * 0.65 + 0.38));
                float3 envRefl = lerp(fallbackRefl, probeRefl * 1.85, smoothstep(0.005, 0.036, probeLum));
                // Wave-slope moonlight crest shimmer keeps far open river alive with rippling liquid speculars!
                float crestShimmer = pow(saturate(length(N.xz) * 2.1 + (h0 - 0.5) * 0.18), 1.7) * (0.28 + 0.72 * fresnel);
                envRefl += _MistColor.rgb * (crestShimmer * 1.15);

                // 4. Crisp Elongated Lantern Reflections + Restrained GGX Specular Glints
                float3 specAcc = float3(0, 0, 0);
                Light mainL = GetMainLight();
                float3 mainChroma = mainL.color / max(1.0, max(mainL.color.r, max(mainL.color.g, mainL.color.b)));
                float3 Hmain = normalize(mainL.direction + V);
                float pSharp = lerp(240.0, 36.0, rough);
                specAcc += mainChroma * (pow(saturate(dot(N, Hmain)), pSharp) * 0.55);

                #ifdef _ADDITIONAL_LIGHTS
                uint count = GetAdditionalLightsCount();
                for (uint li = 0u; li < count; li++)
                {
                    Light al = GetAdditionalLight(li, IN.posWS);
                    float3 H = normalize(al.direction + V);
                    float sp = pow(saturate(dot(N, H)), pSharp * 0.65);
                    float streak = pow(saturate(dot(N, H)), 18.0) * 0.22;
                    specAcc += min(al.color, float3(2.8, 2.4, 2.0)) * al.distanceAttenuation * (sp * 0.80 + streak);
                }
                #endif

                float mistField = noise2(p * float2(0.24, 0.36) - float2(t * 0.14, 0.0));
                float mistRibbon = smoothstep(0.56, 0.88, mistField) * (0.14 + 0.30 * fresnel) * saturate(depthT);

                float3 col = lerp(refractedWater, envRefl, saturate(0.22 + fresnel * 0.74));
                col += _MistColor.rgb * mistRibbon * 0.28;
                // Wide radial + Z-channel abyss mist dissolve so NO straight vertical/horizontal river plane cutoff ever appears!
                float edgeFadeZ = smoothstep(_HalfWidth + 1.5, _HalfWidth - 6.5, abs(IN.posWS.z - _RiverCenter));
                float camDist = length(GetCameraPositionWS() - IN.posWS);
                float farDissolve = 1.0 - smoothstep(26.0, 56.0, camDist);
                float edgeFade = edgeFadeZ * lerp(0.35, 1.0, farDissolve);
                col = lerp(unity_FogColor.rgb * 0.65, col, saturate(edgeFade));
                col = lerp(col, _FoamColor.rgb * (0.68 + 0.32 * f2), totalFoam * 0.62 * edgeFade);
                col += specAcc * edgeFade;

                col = MixFog(col, IN.fogFactor);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
