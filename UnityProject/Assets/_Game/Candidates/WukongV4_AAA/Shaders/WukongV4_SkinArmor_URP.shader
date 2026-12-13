Shader "Zaomeng/WukongV4/SkinArmor_URP"
{
    Properties
    {
        _BaseColor ("Base Tint", Color) = (1, 1, 1, 1)
        _BaseMap ("Base Color (RGB)", 2D) = "white" {}
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Range(0, 2.5)) = 0.88
        _RoughnessMap ("Roughness Map (R)", 2D) = "white" {}
        _RoughnessScale ("Roughness Multiplier", Range(0.05, 1.5)) = 1.0
        _MetallicMap ("Metallic Map (R)", 2D) = "black" {}
        _MetallicScale ("Metallic Multiplier", Range(0, 1.5)) = 1.0
        _OcclusionMap ("Baked 4K AO Map (R)", 2D) = "white" {}
        _OcclusionStrength ("AO Strength", Range(0, 1.5)) = 0.90

        [Header(Pre Integrated Dual Lobe Skin SSS)]
        _SSSStrength ("Skin SSS Strength", Range(0, 1)) = 0.0
        _SSSColor ("SSS Scatter Tint", Color) = (0.92, 0.34, 0.20, 1)
        _BacklitSSS ("Backlit Ear Nose Translucency", Range(0, 1)) = 0.0
        _MicroPoreStrength ("Procedural 8K Skin Micro-Pore Detail", Range(0, 0.5)) = 0.20
        _DynamicSweat ("Runtime Combat Sweat Sheen", Range(0, 1)) = 0.0
        _FieryCheekGlow ("Fiery Eyes Orbital Cheek Bounce", Range(0, 2)) = 0.0

        [Header(Fabric Charlie Sheen Micro Weave and Wet Clearcoat)]
        _ClothSheen ("Fabric Velvet Sheen (Matte Cloth Masked)", Range(0, 1)) = 0.0
        _ClothSheenColor ("Fabric Sheen Color", Color) = (0.92, 0.78, 0.54, 1)
        _MicroWeaveStrength ("Procedural 8K Micro-Weave Detail", Range(0, 0.6)) = 0.22
        _ClearCoat ("Wet / Lacquer Clearcoat", Range(0, 1)) = 0.0
        _ClearCoatSmooth ("Clearcoat Smoothness", Range(0.5, 0.99)) = 0.90

        [Header(Cycles Grade Dual Hemisphere GI and Rim Polish)]
        _AmbientLift ("SH Ambient Floor", Range(0, 0.4)) = 0.075
        _IndirectScale ("Indirect SH Intensity", Range(0.2, 1.4)) = 0.78
        _StudioFillStrength ("Cycles-Grade Bounce Fill", Range(0, 0.6)) = 0.26
        _OralOcclusion ("Oral Cavity Depth Darkening (0 Off / 0.85 Oral)", Range(0, 1)) = 0.0
        _RimStrength ("Soft Side-Back Rim Polish", Range(0, 0.5)) = 0.17
        _RimColor ("Warm Golden Rim Color", Color) = (0.98, 0.86, 0.64, 1)
        _EnvReflectBoost ("Armor & Silk IBL Reflection", Range(0.5, 2.0)) = 1.32
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull Mode", Float) = 2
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
        Cull [_Cull]

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float4 _BaseMap_ST;
            float4 _SSSColor;
            float4 _ClothSheenColor;
            float4 _RimColor;
            half _BumpScale;
            half _RoughnessScale;
            half _MetallicScale;
            half _OcclusionStrength;
            half _SSSStrength;
            half _BacklitSSS;
            half _MicroPoreStrength;
            half _DynamicSweat;
            half _FieryCheekGlow;
            half _ClothSheen;
            half _MicroWeaveStrength;
            half _ClearCoat;
            half _ClearCoatSmooth;
            half _AmbientLift;
            half _IndirectScale;
            half _StudioFillStrength;
            half _OralOcclusion;
            half _RimStrength;
            half _EnvReflectBoost;
        CBUFFER_END

        TEXTURE2D(_BaseMap);      SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap);      SAMPLER(sampler_BumpMap);
        TEXTURE2D(_RoughnessMap); SAMPLER(sampler_RoughnessMap);
        TEXTURE2D(_MetallicMap);  SAMPLER(sampler_MetallicMap);
        TEXTURE2D(_OcclusionMap); SAMPLER(sampler_OcclusionMap);

        float _WukongCamFadeEnable;
        float4 _WukongCamFadeParams;
        float4 _WukongHeroFadeAnchor;
        float _WukongHeroFloorY;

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

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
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
                float4 positionCS  : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float3 positionWS  : TEXCOORD1;
                half3 normalWS     : TEXCOORD2;
                half4 tangentWS    : TEXCOORD3;
                half fogFactor     : TEXCOORD4;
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
                half sign = IN.tangentOS.w * GetOddNegativeScale();
                OUT.tangentWS = half4(nrmIn.tangentWS, sign);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.fogFactor = ComputeFogFactor(posIn.positionCS.z);
                return OUT;
            }

            half GGXTermLocal(half ndh, half rough)
            {
                half a = max(0.045h, rough * rough);
                half a2 = a * a;
                half d = (ndh * a2 - ndh) * ndh + 1.0h;
                return a2 / max(3.14159h * d * d, 1e-4h);
            }

            half3 EvalDirectLight(Light light, half3 N, half3 geomN, half3 V, half3 albedo, half metallic, half rough, half sssMask, half clothMask, half ao)
            {
                half3 L = normalize(light.direction);
                half3 H = normalize(L + V);
                // Grounded deep shadow with only delicate skin subsurface wrap (ZERO milky shadow washout!)
                half softShadow = lerp(light.shadowAttenuation, lerp(0.08h, 1.0h, light.shadowAttenuation), sssMask * 0.45h);
                half atten = light.distanceAttenuation * softShadow;
                half ndl = dot(N, L);
                half gndl = dot(geomN, L);
                half ndv = saturate(dot(N, V));
                half ndh = saturate(dot(N, H));
                half vdh = saturate(dot(V, H));

                // Pre-integrated wrap SSS on living warm skin (face & hands); crisp energy-conserving Lambert on armor/cloth
                half wrap = sssMask * 0.30h + clothMask * 0.08h;
                half diffNdl = saturate((lerp(ndl, gndl, sssMask * 0.20h) + wrap) / (1.0h + wrap));

                // Physically accurate skin terminator blood-scatter band (deep crimson warmth ONLY on terminator!)
                half termBand = smoothstep(-0.24h, 0.12h, gndl) * (1.0h - smoothstep(0.06h, 0.48h, saturate(gndl) * light.shadowAttenuation));
                half3 sssTerm = _SSSColor.rgb * (termBand * sssMask * 0.24h * light.distanceAttenuation);

                // Backlit ear/nose/finger translucency (rich warm crimson rim glow when sun is behind ear!)
                half backWrap = pow(saturate(dot(V, -L)), 2.4h) * 0.78h + saturate(dot(-geomN, L)) * 0.22h;
                half backlit = backWrap * _BacklitSSS * sssMask * (0.28h + 0.72h * pow(1.0h - ndv, 1.45h));
                sssTerm += _SSSColor.rgb * backlit * 0.68h * light.distanceAttenuation;

                // Dual-lobe skin specular (delicate pore oil sheen + smooth satin base + subtle combat sweat glint) vs single crisp GGX on cast bronze armor
                half3 F0 = lerp(half3(0.032h, 0.032h, 0.032h), albedo, metallic);
                half3 F = F0 + (1.0h - F0) * pow(1.0h - vdh, 5.0h);
                half D = GGXTermLocal(ndh, rough);
                half specVis = 0.25h / max(ndv * saturate(ndl) + 0.24h, 0.06h);
                half specAO = lerp(0.38h, 1.0h, ao);
                // Slightly soften broad oily skin specular while keeping crisp micro-glint
                half specScale = lerp(1.0h, 0.68h + 0.16h * _DynamicSweat, sssMask);
                half3 spec = D * F * specVis * saturate(ndl) * specAO * specScale;
                if (sssMask > 0.05h)
                {
                    half tightR = max(0.18h, rough * lerp(0.56h, 0.38h, _DynamicSweat));
                    half skinTightD = GGXTermLocal(ndh, tightR);
                    spec += skinTightD * F * specVis * saturate(ndl) * specAO * ((0.15h + 0.16h * _DynamicSweat) * sssMask);
                }

                if (_ClearCoat > 0.01h)
                {
                    half ccD = GGXTermLocal(ndh, 1.0h - _ClearCoatSmooth);
                    half ccF = 0.04h + 0.96h * pow(1.0h - vdh, 5.0h);
                    spec += ccD * ccF * 0.24h * _ClearCoat * saturate(ndl) * specAO;
                }

                // Charlie velvet fabric sheen strictly on rough woven robe/scarf/sash
                half3 sheen = half3(0, 0, 0);
                if (_ClothSheen > 0.01h && clothMask > 0.01h)
                {
                    half sin2h = max(0.001h, 1.0h - ndh * ndh);
                    half charlie = pow(sin2h, 0.55h) * pow(1.0h - ndv, 1.55h) * saturate(ndl + 0.22h);
                    sheen = _ClothSheenColor.rgb * charlie * _ClothSheen * clothMask * 0.18h * ao;
                }

                // Balanced direct diffuse energy conservation tuned for NineHeaven ACES + Contrast +17
                half3 kd = (1.0h - F) * (1.0h - metallic);
                half directAO = lerp(0.64h, 1.0h, ao);
                half3 diff = kd * albedo * (diffNdl * atten * 0.72h + sssTerm) * directAO;
                return (diff + spec * light.distanceAttenuation * light.shadowAttenuation + sheen * atten) * light.color;
            }

            half4 frag(Varyings IN, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                ApplyWukongCameraDitherFade(IN.positionWS, IN.positionCS);
                half4 bc = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv) * _BaseColor;
                half3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv), _BumpScale);
                half rawRough = SAMPLE_TEXTURE2D(_RoughnessMap, sampler_RoughnessMap, IN.uv).r;
                half metallic = saturate(SAMPLE_TEXTURE2D(_MetallicMap, sampler_MetallicMap, IN.uv).r * _MetallicScale);
                half rawAO = SAMPLE_TEXTURE2D(_OcclusionMap, sampler_OcclusionMap, IN.uv).r;
                half ao = lerp(1.0h, saturate(rawAO), _OcclusionStrength);

                half frontSign = IS_FRONT_VFACE(facing, 1.0h, -1.0h);
                if (frontSign < 0.0h)
                {
                    bc.rgb *= 0.72h;
                    ao *= 0.82h;
                }

                // Warm-skin detector (covers BOTH Head face skin AND Body hand/wrist skin; excludes dark fur, ochre robe & bronze!)
                half warmRG = bc.r - bc.b;
                half notYellowRobe = 1.0h - saturate((bc.r - bc.b - 0.26h) * 5.0h) * saturate((bc.g - bc.b - 0.14h) * 4.0h);
                half skinCue = saturate((warmRG - 0.045h) * 5.2h) * (1.0h - metallic) * saturate(bc.r * 2.1h) * lerp(1.0h, notYellowRobe, 0.75h);
                half sssMask = _SSSStrength * skinCue;

                // Subtle healthy living warmth on slightly pale/chalky hand skin when _SSSStrength is active
                bc.rgb = lerp(bc.rgb, bc.rgb * half3(1.03h, 0.985h, 0.945h), sssMask * 0.45h);

                half roughFloor = lerp(lerp(0.42h, 0.30h, _DynamicSweat * sssMask), 0.20h, metallic);
                half rough = saturate(max(rawRough * _RoughnessScale - _DynamicSweat * sssMask * 0.09h, roughFloor));
                half clothMask = (1.0h - metallic) * smoothstep(0.56h, 0.72h, rough) * (1.0h - skinCue * 0.85h);

                // Distance-faded Procedural 8K Skin Micro-Pore Detail (organic macro pores up close, ZERO far noise!)
                if (_MicroPoreStrength > 0.005h && sssMask > 0.08h)
                {
                    float2 pUV = IN.uv * 1750.0;
                    float pDeriv = max(length(ddx(pUV)), length(ddy(pUV)));
                    half pFade = saturate(1.0h - smoothstep(0.65h, 1.95h, (half)pDeriv));
                    half p1 = sin(pUV.x + sin(pUV.y * 0.73)) * cos(pUV.y + cos(pUV.x * 0.81));
                    half p2 = sin(pUV.x * 1.91 - pUV.y * 1.37) * cos(pUV.x * 1.13 + pUV.y * 1.77);
                    half pAmt = _MicroPoreStrength * sssMask * pFade;
                    nTS.xy += half2((p1 + p2 * 0.6h) * 0.16h, (p1 - p2 * 0.6h) * 0.16h) * pAmt;
                    nTS = normalize(nTS);
                    rough = saturate(rough + p1 * 0.035h * pAmt);
                }

                // Distance-faded Procedural 8K Micro-Weave on woven cloth (V19: early anti-moire cutoff kills wavy banding in 06/07!)
                if (_MicroWeaveStrength > 0.005h && clothMask > 0.05h)
                {
                    float2 uvFreq = IN.uv * 1150.0;
                    float uvDeriv = max(length(ddx(uvFreq)), length(ddy(uvFreq)));
                    half fade = saturate(1.0h - smoothstep(0.38h, 1.15h, (half)uvDeriv));
                    half wx = sin(uvFreq.x);
                    half wy = sin(uvFreq.y);
                    half weaveStrength = _MicroWeaveStrength * 0.52h * clothMask * fade;
                    nTS.xy += half2(wx * wy * 0.20h, (wx - wy) * 0.14h) * weaveStrength;
                    nTS = normalize(nTS);
                    rough = saturate(rough + (wx * wy) * 0.040h * weaveStrength);
                }

                // Ground-contact AO darkening on boot soles within 8.5cm of stone deck (eliminates hovering boot look in 08!)
                if (_WukongHeroFloorY > -900.0)
                {
                    float hAboveFloor = IN.positionWS.y - _WukongHeroFloorY;
                    if (hAboveFloor >= -0.05 && hAboveFloor < 0.095)
                    {
                        half soleAO = lerp(0.42h, 1.0h, smoothstep(0.002, 0.090, hAboveFloor));
                        ao *= soleAO;
                    }
                }

                half3 nWS = normalize(IN.normalWS) * frontSign;
                half3 tWS = normalize(IN.tangentWS.xyz);
                half3 bWS = normalize(cross(nWS, tWS) * IN.tangentWS.w);
                half3 N = normalize(TransformTangentToWorld(nTS, half3x3(tWS, bWS, nWS)));
                half3 V = normalize(GetWorldSpaceNormalizeViewDir(IN.positionWS));

                // Geometric Specular Anti-Aliasing (Kaplanyan/Toksvig variance roughness -> eliminates crunchy/sparkly 4K normal aliasing!)
                float3 dNdx = ddx(N);
                float3 dNdy = ddy(N);
                half normalVar = saturate((half)(dot(dNdx, dNdx) + dot(dNdy, dNdy)));
                rough = sqrt(saturate(rough * rough + normalVar * 0.36h));

                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half3 col = EvalDirectLight(mainLight, N, nWS, V, bc.rgb, metallic, rough, sssMask, clothMask, ao);

                #ifdef _ADDITIONAL_LIGHTS
                uint count = GetAdditionalLightsCount();
                for (uint i = 0u; i < count; ++i)
                {
                    Light addLight = GetAdditionalLight(i, IN.positionWS);
                    col += EvalDirectLight(addLight, N, nWS, V, bc.rgb, metallic, rough, sssMask, clothMask, ao);
                }
                #endif

                // Grounded dark-fantasy scene SH + deep 4K OptiX AO (ZERO pale linear studioGI washout!)
                half3 mainDir = normalize(mainLight.direction);
                half3 sh = max(SampleSH(N) * _IndirectScale, half3(_AmbientLift, _AmbientLift, _AmbientLift));

                half3 F0 = lerp(half3(0.034h, 0.034h, 0.034h), bc.rgb, metallic);
                half3 reflDir = reflect(-V, N);
                half3 envRefl = GlossyEnvironmentReflection(reflDir, rough, 1.0h);
                half ndv = saturate(dot(N, V));
                half3 fres = F0 + (max(half3(1.0h - rough, 1.0h - rough, 1.0h - rough), F0) - F0) * pow(1.0h - ndv, 4.8h);
                half matteDamp = saturate(1.0h - rough * 0.80h);
                half iblWeight = (0.14h * matteDamp + 1.05h * metallic + 0.36h * _ClearCoat) * _EnvReflectBoost * (ao * ao);
                col += bc.rgb * (1.0h - metallic) * sh * ao + envRefl * fres * iblWeight;

                // Realistic deep mouth-cavity shadow falloff on oral arches & tongue
                if (_OralOcclusion > 0.01h)
                {
                    half facingOut = saturate(dot(N, V));
                    half cavityShade = lerp(1.0h, 0.22h + 0.78h * pow(facingOut, 1.35h), _OralOcclusion);
                    col *= cavityShade;
                }

                // Subtle sunlit-only warm antique-gold grazing Rim (ZERO white/blue washout in shadow!)
                half sideBackWrap = saturate(dot(N, mainDir) * 0.45h + 0.55h) * (0.15h + 0.85h * mainLight.shadowAttenuation);
                half rimPow = pow(1.0h - ndv, 3.6h);
                half3 rimTint = lerp(_RimColor.rgb * bc.rgb, _RimColor.rgb * (bc.rgb + 0.35h), metallic * 0.65h);
                half rimFactor = rimPow * _RimStrength * sideBackWrap * (0.65h + 0.65h * metallic) * (ao * ao) * (1.0h - _OralOcclusion);
                col += rimTint * rimFactor * (0.45h + 0.55h * mainLight.color);

                // Warm molten-gold orbital cheek bounce when Fiery Eyes ignite (subtle cinema glow on skin sockets!)
                if (_FieryCheekGlow > 0.01h && sssMask > 0.10h)
                {
                    half orbitalAO = saturate((0.88h - rawAO) * 2.4h) * saturate(1.0h - ndv * 0.35h);
                    col += half3(1.15h, 0.42h, 0.05h) * (orbitalAO * sssMask * _FieryCheekGlow * 0.14h);
                }

                col = MixFog(col, IN.fogFactor);
                return half4(col, 1.0h);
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
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };

            Varyings ShadowPassVertex(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 nrmWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, nrmWS, _LightDirection));
                #if UNITY_REVERSED_Z
                    OUT.positionCS.z = min(OUT.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    OUT.positionCS.z = max(OUT.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return OUT;
            }
            half4 ShadowPassFragment(Varyings IN) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask 0
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing
            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            Varyings DepthVert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                return OUT;
            }
            half4 DepthFrag(Varyings IN) : SV_Target
            {
                ApplyWukongCameraDitherFade(IN.positionWS, IN.positionCS);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex DNVert
            #pragma fragment DNFrag
            #pragma multi_compile_instancing
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; half3 normalWS : TEXCOORD0; float3 positionWS : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            Varyings DNVert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = half3(TransformObjectToWorldNormal(IN.normalOS));
                return OUT;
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
