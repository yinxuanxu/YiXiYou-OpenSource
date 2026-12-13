Shader "Zaomeng/NineHeaven/GlacialIce_URP"
{
    Properties
    {
        _IceColor ("Subtle Natural Ice Tint", Color) = (0.72, 0.82, 0.88, 1)
        _FrostColor ("Cloudy Air-Bubble Frost Tint", Color) = (0.88, 0.92, 0.95, 1)
        _RimColor ("Wet Glass Rim Specular Tint", Color) = (0.86, 0.94, 0.99, 1)
        _BumpMap ("Ice Micro-Ripple Normal", 2D) = "bump" {}
        _TileScale ("World Tile Scale", Range(0.05, 1.5)) = 0.55
        _BumpScale ("Micro-Ripple Normal Scale", Range(0, 2.5)) = 0.45
        _FrostAmount ("Cloudy Bubble/Frost Density", Range(0, 1)) = 0.32
        _Smoothness ("Wet Ice Smoothness", Range(0.2, 0.99)) = 0.96
        _FresnelGlow ("Wet Rim Reflection Boost", Range(0, 1.5)) = 0.65
        _Opacity ("Refraction Cloudiness", Range(0.15, 1.0)) = 0.42
    }
    SubShader
    {
        // True Photographic Wet Refractive Ice (URP 14):
        // - Renders in Transparent queue AFTER _CameraOpaqueTexture capture so every icicle genuinely refracts the cave rock, eaves & lanterns behind it!
        // - Uses ZWrite On + Blend Off (refracted composite written cleanly to framebuffer) -> ZERO overlapping transparent dark sorting bands!
        // - Near-colorless clear water-ice + subtle milky trapped micro-bubbles + crisp wet glass Fresnel reflections (ZERO cartoon neon-blue crystal look!).
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }
        ZWrite On
        ZTest LEqual
        Blend Off
        Cull Back

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _IceColor;
                float4 _FrostColor;
                float4 _RimColor;
                float _TileScale;
                half _BumpScale;
                half _FrostAmount;
                half _Smoothness;
                half _FresnelGlow;
                half _Opacity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float fogCoord : TEXCOORD2;
                float4 shadowCoord : TEXCOORD3;
            };

            float Hash31(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float Noise3D(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float n000 = Hash31(i + float3(0, 0, 0));
                float n100 = Hash31(i + float3(1, 0, 0));
                float n010 = Hash31(i + float3(0, 1, 0));
                float n110 = Hash31(i + float3(1, 1, 0));
                float n001 = Hash31(i + float3(0, 0, 1));
                float n101 = Hash31(i + float3(1, 0, 1));
                float n011 = Hash31(i + float3(0, 1, 1));
                float n111 = Hash31(i + float3(1, 1, 1));
                float nx00 = lerp(n000, n100, f.x);
                float nx10 = lerp(n010, n110, f.x);
                float nx01 = lerp(n001, n101, f.x);
                float nx11 = lerp(n011, n111, f.x);
                return lerp(lerp(nx00, nx10, f.y), lerp(nx01, nx11, f.y), f.z);
            }

            // Soft organic fBm for real cloudy trapped micro-bubbles inside freezing water (NO sharp geometric zebra stripes!)
            float BubbleCloudFBM(float3 p)
            {
                float v = 0.0;
                v += Noise3D(p * 1.4) * 0.55;
                v += Noise3D(p * 3.1 + float3(2.3, 5.1, 1.7)) * 0.30;
                v += Noise3D(p * 7.2 + float3(6.8, 1.9, 4.4)) * 0.15;
                return v;
            }

            // Razor-sharp wet water-film specular highlight (IOR ~ 1.31)
            float WetGlassSpec(float3 N, float3 V, float3 L, float smoothness)
            {
                float3 H = normalize(V + L);
                float ndoth = saturate(dot(N, H));
                float ndotl = saturate(dot(N, L));
                float pSharp = lerp(90.0, 720.0, smoothness);
                float pMid   = lerp(22.0, 88.0, smoothness);
                float sharp = pow(ndoth, pSharp) * (pSharp * 0.015 + 0.5);
                float mid   = pow(ndoth, pMid) * 0.11;
                return (sharp + mid) * ndotl;
            }

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posIn = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs nrmIn = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);
                OUT.positionCS = posIn.positionCS;
                OUT.positionWS = posIn.positionWS;
                OUT.normalWS = nrmIn.normalWS;
                OUT.fogCoord = ComputeFogFactor(posIn.positionCS.z);
                OUT.shadowCoord = GetShadowCoord(posIn);
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float3 wn = normalize(IN.normalWS);
                float3 blend = pow(abs(wn), 4.0);
                blend /= max(blend.x + blend.y + blend.z, 1e-4);

                // Subtle organic wet melt-ripple normal perturbation (keeps icicle ridges sleek & glassy, not gritty rock!)
                float tile = _TileScale * 0.75;
                float3 tnX = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.positionWS.zy * tile), _BumpScale * 0.32);
                float3 tnY = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.positionWS.xz * tile), _BumpScale * 0.32);
                float3 tnZ = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.positionWS.xy * tile), _BumpScale * 0.32);
                float3 triN = normalize(float3(wn.x >= 0 ? tnX.z : -tnX.z, tnX.y, tnX.x) * blend.x
                                      + float3(tnY.x, wn.y >= 0 ? tnY.z : -tnY.z, tnY.y) * blend.y
                                      + float3(tnZ.x, tnZ.y, wn.z >= 0 ? tnZ.z : -tnZ.z) * blend.z);
                float3 nWS = normalize(lerp(wn, triN, 0.22));

                float3 viewWS = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                float ndotv = saturate(dot(nWS, viewWS));
                // Real dielectric Fresnel for water-ice (F0 = 0.018 at IOR 1.31, rising sharply at grazing edges!)
                float fresnel = 0.02 + 0.98 * pow(1.0 - ndotv, 4.2);
                float edgeRim = pow(1.0 - ndotv, 2.4);

                // 1. REAL SCREEN-SPACE REFRACTION OF THE SCENE BEHIND THE ICE (_CameraOpaqueTexture)
                float2 screenUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                float3 nVS = TransformWorldToViewDir(nWS, true);
                // Cylindrical icicle optical lensing bends background pixels along view-space normal!
                float refrStrength = lerp(0.028, 0.014, _FrostAmount) * (0.45 + 0.55 * (1.0 - ndotv));
                float2 baseRefrUV = clamp(screenUV + nVS.xy * refrStrength, 0.002, 0.998);

                // 5-tap frosted blur kernel simulates real cloudy internal ice scattering through refracted background!
                float blurRad = 0.0018 + _FrostAmount * 0.0038;
                float3 refrBg = SampleSceneColor(baseRefrUV) * 0.36;
                refrBg += SampleSceneColor(clamp(baseRefrUV + float2( blurRad,  blurRad), 0.002, 0.998)) * 0.16;
                refrBg += SampleSceneColor(clamp(baseRefrUV + float2(-blurRad,  blurRad), 0.002, 0.998)) * 0.16;
                refrBg += SampleSceneColor(clamp(baseRefrUV + float2( blurRad, -blurRad), 0.002, 0.998)) * 0.16;
                refrBg += SampleSceneColor(clamp(baseRefrUV + float2(-blurRad, -blurRad), 0.002, 0.998)) * 0.16;

                // Subtle physical water-ice absorption tint (very low saturation — clear ice is 90% colorless, only tiny cool cyan shift!)
                float3 clearTint = lerp(float3(1.0, 1.0, 1.0), lerp(float3(0.86, 0.92, 0.95), _IceColor.rgb, 0.35), 0.38);
                float3 transmitted = refrBg * clearTint;

                // 2. TRAPPED MICRO-BUBBLE CLOUDINESS & SUBTLE RIME FROST (milky white-grey inside thicker ice, NOT cartoon blue!)
                float3 refrRay = refract(-viewWS, nWS, 1.0 / 1.31);
                float3 pBubble = IN.positionWS + refrRay * 0.16;
                // Elongated vertical trapped air-bubble clouds typical of real freezing drip icicles
                float bubbleCloud = BubbleCloudFBM(float3(pBubble.x * 2.2, pBubble.y * 0.75, pBubble.z * 2.2));
                float milkyCore = smoothstep(0.42, 0.80, bubbleCloud) * _FrostAmount * lerp(0.55, 0.95, ndotv);
                // Powdery white hoarfrost resting subtly on upward-facing frozen shelves
                float upFrost = smoothstep(0.56, 0.92, nWS.y) * smoothstep(0.35, 0.75, bubbleCloud) * _FrostAmount * 0.85;
                float cloudiness = saturate(milkyCore * 0.36 + upFrost * 0.52 + _Opacity * 0.12);

                // Near-colorless clear wet ice with delicate frozen air-bubble wisps (gleaming transparent glass, NOT opaque white wax!)
                float3 frostBaseColor = lerp(float3(0.84, 0.90, 0.94), _FrostColor.rgb, 0.45);
                float effSmoothness = lerp(_Smoothness, 0.48, upFrost);
                float perceptualRoughness = saturate(1.0 - effSmoothness);

                // 3. LIGHTING: Environment Reflections + Main Light + Energy-Conserving Additional Lights
                float3 ambientSH = SampleSH(nWS);
                float3 reflDir = reflect(-viewWS, nWS);
                float3 envRefl = GlossyEnvironmentReflection(reflDir, perceptualRoughness, 1.0);

                Light mainLight = GetMainLight(IN.shadowCoord);
                float mainAtten = mainLight.distanceAttenuation * mainLight.shadowAttenuation;
                float ndotl = saturate(dot(nWS, mainLight.direction));
                float wrapMain = saturate((dot(nWS, mainLight.direction) + 0.45) / 1.45);

                float3 scatterLight = ambientSH * 0.42 + mainLight.color * (wrapMain * mainAtten * 0.48) + float3(0.025, 0.032, 0.042);
                float3 specTotal = mainLight.color * WetGlassSpec(nWS, viewWS, mainLight.direction, effSmoothness) * mainAtten * 1.25;

                #ifdef _ADDITIONAL_LIGHTS
                uint addCount = GetAdditionalLightsCount();
                for (uint li = 0u; li < addCount; ++li)
                {
                    Light addL = GetAdditionalLight(li, IN.positionWS, half4(1, 1, 1, 1));
                    float rawAtten = addL.distanceAttenuation * addL.shadowAttenuation;
                    float softAtten = rawAtten / (1.0 + rawAtten * 0.85);
                    float aWrap = saturate((dot(nWS, addL.direction) + 0.45) / 1.45);
                    float aBack = pow(saturate(dot(viewWS, -addL.direction + nWS * 0.35)), 3.2);

                    scatterLight += addL.color * (aWrap * 0.28 + aBack * 0.22) * softAtten;
                    specTotal    += addL.color * WetGlassSpec(nWS, viewWS, addL.direction, effSmoothness) * softAtten * 1.15;
                }
                #endif

                float3 milkyIce = frostBaseColor * scatterLight;

                // Blend real refracted background (clear glass ice) with delicate internal bubble wisps
                float3 bodyCol = lerp(transmitted, milkyIce, cloudiness);

                // Layer razor-sharp wet glass Fresnel reflection + pinpoint specular highlights (true wet transparent ice look!)
                float reflStrength = saturate(fresnel * (0.78 + _FresnelGlow * 0.40)) * (1.0 - upFrost * 0.65);
                float3 grazingEdge = lerp(envRefl, _RimColor.rgb * (ambientSH * 0.72 + 0.20), 0.28);
                float3 col = lerp(bodyCol, grazingEdge, reflStrength * 0.82)
                           + specTotal * (1.0 - upFrost * 0.60)
                           + _RimColor.rgb * (edgeRim * 0.16 * _FresnelGlow * saturate(length(scatterLight)));

                col = MixFog(col, IN.fogCoord);
                return half4(col, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            float3 _LightDirection;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings ShadowVert(Attributes IN)
            {
                Varyings OUT;
                float3 positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection));
                #if UNITY_REVERSED_Z
                    OUT.positionCS.z = min(OUT.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    OUT.positionCS.z = max(OUT.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return OUT;
            }

            half4 ShadowFrag(Varyings IN) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
