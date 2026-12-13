Shader "Zaomeng/WukongV4/LiveEye_URP"
{
    Properties
    {
        _BaseColor ("Eye Tint", Color) = (1, 1, 1, 1)
        _BaseMap ("Iris & Sclera (RGB)", 2D) = "white" {}
        _IrisParallax ("Cornea Refraction Parallax", Range(0, 0.05)) = 0.020
        _PupilContrast ("Iris Fiber Contrast", Range(0.5, 2.0)) = 1.22
        _EyelidAO ("Upper Eyelid Cast Shadow", Range(0, 0.95)) = 0.78
        _SocketAO ("Orbital Corner Shadow", Range(0, 0.8)) = 0.42
        _CorneaSmoothness ("Wet Cornea Smoothness", Range(0.85, 0.995)) = 0.985
        _CatchlightStrength ("Primary Sun Catchlight", Range(0, 2.5)) = 1.45
        _TearLineStrength ("Lower Tear Meniscus Glint", Range(0, 1.5)) = 0.48

        [Header(Fiery Golden Eyes Skill Glow)]
        _FieryEyesIntensity ("Fiery Eyes Intensity (Driven by Runtime)", Range(0, 4)) = 0.0
        [HDR] _FieryGlowColor ("Molten Copper-Gold Iris Glow", Color) = (1.65, 0.50, 0.04, 1)
        [HDR] _EmissionColor ("Extra Skill Emission", Color) = (0, 0, 0, 1)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }
        LOD 300
        Cull Back
        ZWrite On

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float4 _BaseMap_ST;
            float4 _FieryGlowColor;
            float4 _EmissionColor;
            half _IrisParallax;
            half _PupilContrast;
            half _EyelidAO;
            half _SocketAO;
            half _CorneaSmoothness;
            half _CatchlightStrength;
            half _TearLineStrength;
            half _FieryEyesIntensity;
        CBUFFER_END

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

        float _WukongCamFadeEnable;
        float4 _WukongCamFadeParams;
        float4 _WukongHeroFadeAnchor;

        void ApplyWukongCameraDitherFade(float3 posWS, float4 posCS)
        {
            if (_WukongCamFadeEnable < 0.5) return;
            float fadeEnd = max(0.05, _WukongCamFadeParams.x);
            float fadeStart = max(fadeEnd + 0.05, _WukongCamFadeParams.y);
            float3 fadeRef = (_WukongHeroFadeAnchor.w > 0.5) ? _WukongHeroFadeAnchor.xyz : posWS;
            float camDist = length(_WorldSpaceCameraPos - fadeRef);
            if (camDist >= fadeStart) return;
            float fade = smoothstep(fadeEnd, fadeStart, camDist);
            uint2 p = uint2(posCS.xy) & 3u;
            uint b0 = (((p.x ^ p.y) & 1u) << 3u) | ((p.y & 1u) << 2u);
            uint b1 = ((((p.x >> 1u) ^ (p.y >> 1u)) & 1u) << 1u) | ((p.y >> 1u) & 1u);
            float thresh = ((float)(b0 | b1) + 0.5) * 0.0625;
            clip(fade - thresh);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS    : TEXCOORD2;
                half4 tangentWS   : TEXCOORD3;
                half fogFactor    : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                VertexPositionInputs posIn = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs nrmIn = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);
                OUT.positionCS = posIn.positionCS;
                OUT.positionWS = posIn.positionWS;
                OUT.normalWS = half3(nrmIn.normalWS);
                OUT.tangentWS = half4(nrmIn.tangentWS, IN.tangentOS.w * GetOddNegativeScale());
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.fogFactor = ComputeFogFactor(posIn.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                ApplyWukongCameraDitherFade(IN.positionWS, IN.positionCS);
                half3 N = normalize(IN.normalWS);
                half3 T = normalize(IN.tangentWS.xyz);
                half3 B = normalize(cross(N, T) * IN.tangentWS.w);
                half3 V = normalize(GetWorldSpaceNormalizeViewDir(IN.positionWS));

                // Cornea refraction strictly over the amber-gold iris ring (keeps sclera natural & pupil razor sharp)
                half3 rawTex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).rgb;
                half irisWarmth = saturate((rawTex.r - rawTex.b - 0.16h) * 4.5h);
                half3 viewTS = half3(dot(V, T), dot(V, B), max(0.30h, dot(V, N)));
                float2 refrUV = IN.uv - (viewTS.xy / viewTS.z) * (_IrisParallax * irisWarmth);

                half3 texCol = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, refrUV).rgb * _BaseColor.rgb;
                half lum = dot(texCol, half3(0.299h, 0.587h, 0.114h));
                half pupilMask = smoothstep(0.14h, 0.045h, lum);
                half irisMask = saturate((texCol.r - texCol.b - 0.14h) * 4.2h) * (1.0h - pupilMask);

                // Preserve rich deep amber-brown iris stroma fibers, confident dark pupil & crisp dark outer limbal ring (ZERO crazy pinhole stare!)
                float2 centeredUV = IN.uv - 0.5;
                half uvRad = (half)length(centeredUV);
                half enlargedPupil = smoothstep(0.115h, 0.082h, uvRad);
                half finalPupil = max(pupilMask, enlargedPupil);
                half limbalRing = smoothstep(0.185h, 0.225h, uvRad) * (1.0h - smoothstep(0.225h, 0.255h, uvRad));
                half irisMidRing = irisMask * (1.0h - finalPupil) * (1.0h - limbalRing * 0.85h);

                texCol = lerp(texCol, pow(max(texCol, 1e-4h), _PupilContrast), irisMask);
                texCol = lerp(texCol, texCol * 0.32h, limbalRing * 0.78h);
                texCol = lerp(texCol, half3(0.008h, 0.006h, 0.006h), finalPupil);

                // TRUE WORLD-VERTICAL UPPER EYELID CAST SHADOW (grounds eyeball deeply under fierce brow!)
                half upperLidMask = smoothstep(-0.08h, 0.42h, N.y);
                half upperLidShadow = lerp(1.0h, 0.22h, upperLidMask * _EyelidAO);

                // Soft orbital eye-socket corner darkening & warm pink caruncle vascular tint on outer sclera
                half cornerMask = smoothstep(0.20h, 0.48h, uvRad);
                half socketShadow = lerp(1.0h, 0.58h, cornerMask * _SocketAO);
                half3 scleraWarmTint = lerp(half3(1.0h, 1.0h, 1.0h), half3(1.0h, 0.86h, 0.82h), cornerMask * (1.0h - irisMask) * 0.55h);
                texCol *= scleraWarmTint;

                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half3 L = normalize(mainLight.direction);
                half3 H = normalize(L + V);
                half ndl = saturate((dot(N, L) + 0.35h) / 1.35h);
                half atten = lerp(0.55h, mainLight.shadowAttenuation, 0.65h);

                // Dual wet-cornea catchlight (primary sharp pinpoint sun glint + secondary soft sky reflection + lower tear meniscus)
                half rough = 1.0h - _CorneaSmoothness;
                half catchSpec1 = pow(saturate(dot(N, H)), 420.0h) * _CatchlightStrength * (1.0h - upperLidMask * 0.65h);
                half3 skyFillDir = normalize(half3(-L.x * 0.6h, 0.65h, -L.z * 0.6h));
                half catchSpec2 = pow(saturate(dot(N, normalize(skyFillDir + V))), 160.0h) * (_CatchlightStrength * 0.26h);
                half tearMeniscus = smoothstep(-0.16h, -0.44h, N.y) * pow(1.0h - saturate(dot(N, V)), 2.2h) * _TearLineStrength;
                half3 envRefl = GlossyEnvironmentReflection(reflect(-V, N), rough, 1.0h);
                half fres = 0.035h + 0.965h * pow(1.0h - saturate(dot(N, V)), 5.0h);

                half3 sh = max(SampleSH(N), half3(0.065h, 0.058h, 0.055h));
                half totalOcc = upperLidShadow * socketShadow;
                half3 col = texCol * (sh * 0.62h + mainLight.color * ndl * atten * 0.52h) * totalOcc;
                col += mainLight.color * (catchSpec1 + tearMeniscus * 0.45h) + half3(0.85h, 0.90h, 1.0h) * catchSpec2 * 0.55h;
                col += envRefl * fres * 0.24h * (0.45h + 0.55h * upperLidShadow);

                // 接入地府灯笼等 URP 点光源，令双眸在暗夜也能映出温润细腻的眼神光，同时眼白自然压暗绝不瞪眼发亮！
                #ifdef _ADDITIONAL_LIGHTS
                uint addEyeCount = GetAdditionalLightsCount();
                for (uint ei = 0u; ei < addEyeCount; ++ei)
                {
                    Light addL = GetAdditionalLight(ei, IN.positionWS);
                    half3 aL = normalize(addL.direction);
                    half3 aH = normalize(aL + V);
                    half aAtten = addL.distanceAttenuation * lerp(0.55h, addL.shadowAttenuation, 0.65h);
                    half aNdl = saturate((dot(N, aL) + 0.30h) / 1.30h);
                    half aCatch = pow(saturate(dot(N, aH)), 380.0h) * _CatchlightStrength * 0.75h * (1.0h - upperLidMask * 0.65h);
                    col += (texCol * (aNdl * 0.52h * totalOcc) + aCatch) * aAtten * addL.color;
                }
                #endif

                // Heroic smoldering molten-amber Fiery Eyes strictly inside mid-iris fibers (deep obsidian pupil & dark limbal ring intact, NEVER neon yellow!)
                half ang = (half)atan2(centeredUV.y, centeredUV.x);
                half shimmer = 0.80h + 0.20h * sin(ang * 10.0h - _Time.y * 5.0h + uvRad * 28.0h);
                half fiberDetail = saturate(lum * 1.65h + 0.12h);
                half activeGlow = saturate(_FieryEyesIntensity * 0.26h);
                half3 moltenGold = half3(1.35h, 0.42h, 0.03h);
                col += moltenGold * irisMidRing * fiberDetail * shimmer * activeGlow * (0.45h + 0.55h * upperLidShadow);
                col += _EmissionColor.rgb * irisMidRing * fiberDetail;

                col = MixFog(col, IN.fogFactor);
                return half4(col, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };
            Varyings DepthVert(Attributes IN) { Varyings O; float3 posWS = TransformObjectToWorld(IN.positionOS.xyz); O.positionWS = posWS; O.positionCS = TransformWorldToHClip(posWS); return O; }
            half4 DepthFrag(Varyings IN) : SV_Target { ApplyWukongCameraDitherFade(IN.positionWS, IN.positionCS); return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex DNVert
            #pragma fragment DNFrag
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; half3 normalWS : TEXCOORD0; float3 positionWS : TEXCOORD1; };
            Varyings DNVert(Attributes IN)
            {
                Varyings O;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                O.positionWS = posWS;
                O.positionCS = TransformWorldToHClip(posWS);
                O.normalWS = half3(TransformObjectToWorldNormal(IN.normalOS));
                return O;
            }
            half4 DNFrag(Varyings IN) : SV_Target
            {
                ApplyWukongCameraDitherFade(IN.positionWS, IN.positionCS);
                return half4(NormalizeNormalPerPixel(IN.normalWS), 0.0h);
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
