Shader "Zaomeng/WukongV4/TatteredCape_URP"
{
    Properties
    {
        _BaseColor ("Silk Tint", Color) = (1, 1, 1, 1)
        _BaseMap ("Woven Silk Albedo (RGB)", 2D) = "white" {}
        _BumpMap ("Raw Silk Weave Normal", 2D) = "bump" {}
        _BumpScale ("Weave Normal Strength", Range(0, 2.5)) = 0.92
        _RoughnessMap ("Roughness Map (R)", 2D) = "white" {}
        _AlphaMap ("Frayed Thread Alpha (R)", 2D) = "white" {}
        _Cutoff ("Fray Alpha Cutoff", Range(0.05, 0.9)) = 0.36

        [Header(Raw Silk Charlie Sheen and Backlit Translucency)]
        _SheenStrength ("Silk Sheen Strength", Range(0, 1.2)) = 0.62
        _SheenColor ("Silk Sheen Tint", Color) = (1.0, 0.68, 0.48, 1)
        _Translucency ("Backlit Silk Glow", Range(0, 0.8)) = 0.34
        _AmbientLift ("SH Ambient Lift", Range(0, 0.5)) = 0.14
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "TransparentCutout"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "AlphaTest"
        }
        LOD 300
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float4 _BaseMap_ST;
            float4 _SheenColor;
            half _BumpScale;
            half _Cutoff;
            half _SheenStrength;
            half _Translucency;
            half _AmbientLift;
        CBUFFER_END

        TEXTURE2D(_BaseMap);      SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap);      SAMPLER(sampler_BumpMap);
        TEXTURE2D(_RoughnessMap); SAMPLER(sampler_RoughnessMap);
        TEXTURE2D(_AlphaMap);     SAMPLER(sampler_AlphaMap);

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

        struct CapeAttributes
        {
            float4 positionOS : POSITION;
            float3 normalOS   : NORMAL;
            float4 tangentOS  : TANGENT;
            float2 uv         : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct CapeVaryings
        {
            float4 positionCS : SV_POSITION;
            float2 uv         : TEXCOORD0;
            float3 positionWS : TEXCOORD1;
            half3 normalWS    : TEXCOORD2;
            half4 tangentWS   : TEXCOORD3;
            half fogFactor    : TEXCOORD4;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        CapeVaryings CapeVert(CapeAttributes IN)
        {
            CapeVaryings OUT;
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

        half3 ShadeCape(CapeVaryings IN, half frontSign)
        {
            half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).rgb * _BaseColor.rgb;
            if (frontSign < 0.0h) albedo *= 0.80h;
            half rough = saturate(SAMPLE_TEXTURE2D(_RoughnessMap, sampler_RoughnessMap, IN.uv).r);
            half3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv), _BumpScale);

            half3 nWS = normalize(IN.normalWS) * frontSign;
            // Gram-Schmidt safe tangent orthogonalization: Unity PhysX Cloth updates normals without rotating rest tangents,
            // preventing cross(nWS, tWS)==0 -> NaN -> solid flat-fog grey quad streaks on live folded cloth!
            half3 tRaw = IN.tangentWS.xyz - nWS * dot(IN.tangentWS.xyz, nWS);
            half tSq = dot(tRaw, tRaw);
            half3 fallbackT = abs(nWS.y) < 0.9h ? half3(0.0h, 1.0h, 0.0h) : half3(1.0h, 0.0h, 0.0h);
            fallbackT = normalize(fallbackT - nWS * dot(fallbackT, nWS));
            half3 tWS = (tSq > 1e-4h) ? (tRaw * rsqrt(tSq)) : fallbackT;
            half3 bRaw = cross(nWS, tWS) * (IN.tangentWS.w < 0.0h ? -1.0h : 1.0h);
            half3 bWS = normalize(bRaw + half3(1e-5h, 0.0h, 0.0h));
            half3 N = normalize(TransformTangentToWorld(nTS, half3x3(tWS, bWS, nWS)));
            half3 V = normalize(GetWorldSpaceNormalizeViewDir(IN.positionWS));

            float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
            Light mainLight = GetMainLight(shadowCoord);
            half3 L = normalize(mainLight.direction);
            half3 H = normalize(L + V);
            half atten = mainLight.distanceAttenuation * lerp(0.05h, 1.0h, mainLight.shadowAttenuation);

            half ndl = saturate((dot(N, L) + 0.12h) / 1.12h);
            half ndv = saturate(dot(N, V));
            half ndh = saturate(dot(N, H));

            // Raw-silk Charlie velvet retro-reflective sheen (deep rich crimson, 0 milky lift!)
            half sin2h = max(0.001h, 1.0h - ndh * ndh);
            half sheen = pow(sin2h, 0.55h) * pow(1.0h - ndv, 1.8h) * _SheenStrength * (1.0h - rough * 0.45h) * 0.32h;
            half rimSilk = pow(1.0h - ndv, 3.4h) * 0.10h * atten;

            // Warm crimson sunlit translucency ONLY when backlit by sun
            half backTransmit = (pow(saturate(dot(V, -L)), 2.8h) * 0.75h + saturate(dot(-N, L)) * 0.25h) * _Translucency * (0.20h + 0.80h * atten);

            half3 sh = max(SampleSH(N) * 0.48h, half3(_AmbientLift * 0.40h, _AmbientLift * 0.40h, _AmbientLift * 0.40h));
            half3 col = albedo * (sh + mainLight.color * (ndl * atten * 0.72h + backTransmit))
                      + _SheenColor.rgb * (sheen + rimSilk) * mainLight.color * (0.20h + 0.80h * atten);

            return MixFog(col, IN.fogFactor);
        }
        ENDHLSL

        // Pass 1: Core Woven Silk (Depth-Writing + MSAA AlphaToMask)
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On
            AlphaToMask On

            HLSLPROGRAM
            #pragma vertex CapeVert
            #pragma fragment fragCore
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            half4 fragCore(CapeVaryings IN, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                ApplyWukongCameraDitherFade(IN.positionWS, IN.positionCS);
                half rawAlpha = SAMPLE_TEXTURE2D(_AlphaMap, sampler_AlphaMap, IN.uv).r;
                half aaW = max(fwidth(rawAlpha) * 1.35h, 0.08h);
                half coreAlpha = saturate((rawAlpha - (_Cutoff + 0.08h)) / aaW + 0.5h);
                clip(coreAlpha - 0.08h);
                half frontSign = IS_FRONT_VFACE(facing, 1.0h, -1.0h);
                return half4(ShadeCape(IN, frontSign), coreAlpha);
            }
            ENDHLSL
        }

        // Pass 2: Soft Feathered Frayed Silk Hem (True Alpha Blend, Zero Jagged Cutout!)
        Pass
        {
            Name "CapeSoftFray"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex CapeVert
            #pragma fragment fragFray
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            half4 fragFray(CapeVaryings IN, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                ApplyWukongCameraDitherFade(IN.positionWS, IN.positionCS);
                half rawAlpha = SAMPLE_TEXTURE2D(_AlphaMap, sampler_AlphaMap, IN.uv).r;
                half softAlpha = smoothstep(0.06h, _Cutoff + 0.16h, rawAlpha);
                clip(softAlpha - 0.02h);
                half frontSign = IS_FRONT_VFACE(facing, 1.0h, -1.0h);
                return half4(ShadeCape(IN, frontSign), softAlpha * 0.94h);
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
            Cull Off

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings ShadowVert(Attributes IN)
            {
                Varyings O;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 nrmWS = TransformObjectToWorldNormal(IN.normalOS);
                O.positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, nrmWS, _LightDirection));
                #if UNITY_REVERSED_Z
                    O.positionCS.z = min(O.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    O.positionCS.z = max(O.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                O.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return O;
            }
            half4 ShadowFrag(Varyings IN) : SV_Target
            {
                half alpha = SAMPLE_TEXTURE2D(_AlphaMap, sampler_AlphaMap, IN.uv).r;
                clip(alpha - _Cutoff);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask 0
            Cull Off
            AlphaToMask On
            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; };
            Varyings DepthVert(Attributes IN) { Varyings O; float3 posWS = TransformObjectToWorld(IN.positionOS.xyz); O.positionWS = posWS; O.positionCS = TransformWorldToHClip(posWS); O.uv = TRANSFORM_TEX(IN.uv, _BaseMap); return O; }
            half4 DepthFrag(Varyings IN) : SV_Target { ApplyWukongCameraDitherFade(IN.positionWS, IN.positionCS); clip(SAMPLE_TEXTURE2D(_AlphaMap, sampler_AlphaMap, IN.uv).r - (_Cutoff + 0.08h)); return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Off
            AlphaToMask On
            HLSLPROGRAM
            #pragma vertex DNVert
            #pragma fragment DNFrag
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half3 normalWS : TEXCOORD0; float2 uv : TEXCOORD1; float3 positionWS : TEXCOORD2; };
            Varyings DNVert(Attributes IN)
            {
                Varyings O;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                O.positionWS = posWS;
                O.positionCS = TransformWorldToHClip(posWS);
                O.normalWS = half3(TransformObjectToWorldNormal(IN.normalOS));
                O.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return O;
            }
            half4 DNFrag(Varyings IN, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                ApplyWukongCameraDitherFade(IN.positionWS, IN.positionCS);
                clip(SAMPLE_TEXTURE2D(_AlphaMap, sampler_AlphaMap, IN.uv).r - (_Cutoff + 0.08h));
                half3 nWS = NormalizeNormalPerPixel(IN.normalWS) * IS_FRONT_VFACE(facing, 1.0h, -1.0h);
                return half4(nWS, 1.0h);
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
