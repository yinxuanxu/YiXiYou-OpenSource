Shader "Zaomeng/NineHeaven/EyeAAA_URP"
{
    // 九重天 V4 第四夜终极 3A 活眼着色器（对标悟空 V4 LiveEye_URP：上眼睑投射阴影 + 下睑湿润泪线 + 虹膜纤维 + 招式预警瞳光）
    Properties
    {
        _BaseMap ("Human Iris & Sclera 1K (RGB)", 2D) = "white" {}
        _UseEyeTex ("Use 1K Photoreal Iris Texture (0=Proc 1=Tex)", Float) = 0
        _IrisParallax ("Cornea Refraction Parallax", Range(0, 0.05)) = 0.018
        _PupilContrast ("Iris Fiber Contrast", Range(0.5, 2.0)) = 1.24
        _IrisColor ("Iris Deep Color", Color) = (0.14, 0.09, 0.06, 1)
        _CausticColor ("Iris Caustic / Beast Glow", Color) = (0.55, 0.36, 0.18, 1)
        _GlintIntensity ("Cornea Catchlight Intensity", Float) = 1.95
        _GlowStrength ("Inner Caustic / Glow Strength", Float) = 0.44
        _IsBeast ("Is Beast Eye (0=Human 1=Beast)", Float) = 0
        _GazeDirWS ("Eye Gaze Direction WS (XYZ=dir, W=strength)", Vector) = (0, 0, 0, 0)

        [Header(Wukong V4 Parity Tearline and Eyelid AO)]
        _EyelidAO ("Upper Eyelid Cast AO", Range(0, 0.95)) = 0.74
        _SocketAO ("Orbital Corner Shadow", Range(0, 0.85)) = 0.44
        _TearLineStrength ("Lower Wet Tearline Meniscus", Range(0, 1.5)) = 0.58
        _CorneaSmoothness ("Wet Cornea Smoothness", Range(0.85, 0.995)) = 0.985
        _AlertGlint ("Heavy Telegraph Eye Flash (0..3)", Range(0, 3)) = 0.0
        [HDR] _AlertColor ("Telegraph Eye Flash Color", Color) = (2.8, 0.72, 0.14, 1)
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+5" }
        Cull Back
        ZWrite On

        Pass
        {
            Name "EyeAAAForward"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _IrisColor;
                half4 _CausticColor;
                half4 _AlertColor;
                float _UseEyeTex;
                half _IrisParallax;
                half _PupilContrast;
                float _GlintIntensity;
                float _GlowStrength;
                float _IsBeast;
                float4 _GazeDirWS;
                half _EyelidAO;
                half _SocketAO;
                half _TearLineStrength;
                half _CorneaSmoothness;
                half _AlertGlint;
            CBUFFER_END

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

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
                float3 normalWS   : TEXCOORD0;
                float3 posWS      : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                half4  tangentWS  : TEXCOORD3;
                half   fogFactor  : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                float3 ws = TransformObjectToWorld(IN.positionOS.xyz);
                VertexNormalInputs nrmIn = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);
                OUT.positionCS = TransformWorldToHClip(ws);
                OUT.normalWS = nrmIn.normalWS;
                OUT.tangentWS = half4(nrmIn.tangentWS, IN.tangentOS.w * GetOddNegativeScale());
                OUT.posWS = ws;
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                float3 nWS = normalize(IN.normalWS);
                float3 viewWS = normalize(_WorldSpaceCameraPos - IN.posWS);
                float4 shadowCoord = TransformWorldToShadowCoord(IN.posWS);
                Light mainLight = GetMainLight(shadowCoord);
                float3 L = normalize(mainLight.direction);

                if (_UseEyeTex > 0.5)
                {
                    half3 N = (half3)nWS;
                    half3 T = normalize(IN.tangentWS.xyz);
                    half3 B = normalize(cross(N, T) * IN.tangentWS.w);
                    half3 V = (half3)viewWS;
                    float2 centeredUV = IN.uv - 0.5;
                    half uvRad = (half)length(centeredUV);
                    // Cornea refraction strictly over the iris disc (keeps sclera & pupil razor crisp, matches WukongV4 LiveEye!)
                    half irisZone = 1.0h - smoothstep(0.18h, 0.25h, uvRad);
                    half3 viewTS = half3(dot(V, T), dot(V, B), max(0.32h, dot(V, N)));
                    float2 refrUV = IN.uv - (viewTS.xy / viewTS.z) * (_IrisParallax * irisZone);

                    half3 texCol = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, refrUV).rgb;
                    half pupilM = smoothstep(0.108h, 0.076h, uvRad);
                    half limbalM = smoothstep(0.182h, 0.215h, uvRad) * (1.0h - smoothstep(0.215h, 0.248h, uvRad));
                    half irisRingM = (1.0h - smoothstep(0.21h, 0.25h, uvRad)) * (1.0h - pupilM);

                    texCol = lerp(texCol, pow(max(texCol, 1e-4h), _PupilContrast), irisRingM);
                    texCol = lerp(texCol, texCol * 0.34h, limbalM * 0.78h);
                    texCol = lerp(texCol, half3(0.008h, 0.006h, 0.006h), pupilM);

                    // True world-vertical upper eyelid cast shadow + orbital corner vascular shading
                    half upperLidMask = smoothstep(-0.06h, 0.40h, N.y);
                    half upperLidShadow = lerp(1.0h, 0.24h, upperLidMask * _EyelidAO);
                    half cornerMask = smoothstep(0.22h, 0.46h, uvRad);
                    half socketShadow = lerp(1.0h, 0.54h, cornerMask * _SocketAO);
                    half3 scleraWarm = lerp(half3(1.0h, 1.0h, 1.0h), half3(1.0h, 0.85h, 0.80h), cornerMask * (1.0h - irisRingM) * 0.58h);
                    texCol *= scleraWarm;

                    half3 H = normalize((half3)L + V);
                    half ndl = saturate((dot(N, (half3)L) + 0.36h) / 1.36h);
                    half atten = lerp(0.55h, (half)mainLight.shadowAttenuation, 0.65h);
                    half totalOcc = upperLidShadow * socketShadow;

                    // Dual pinpoint wet-cornea catchlight + lower wet tearline meniscus
                    half catch1 = pow(saturate(dot(N, H)), 420.0h) * (half)_GlintIntensity * (1.0h - upperLidMask * 0.68h);
                    half3 skyDir = normalize(half3(-(half)L.x * 0.6h, 0.68h, -(half)L.z * 0.6h));
                    half catch2 = pow(saturate(dot(N, normalize(skyDir + V))), 155.0h) * ((half)_GlintIntensity * 0.28h);
                    half tearM = smoothstep(-0.14h, -0.42h, N.y) * pow(1.0h - saturate(dot(N, V)), 2.2h) * _TearLineStrength;

                    half rough = 1.0h - _CorneaSmoothness;
                    half3 envRefl = GlossyEnvironmentReflection(reflect(-V, N), rough, 1.0h);
                    half fres = 0.035h + 0.965h * pow(1.0h - saturate(dot(N, V)), 5.0h);
                    half3 sh = max(SampleSH(N), half3(0.08h, 0.072h, 0.068h));

                    // Subtle lower-iris internal light-scattering caustic (living translucent depth!)
                    half caustic = pow(saturate(dot(reflect(-V, N), (half3)L) * 0.5h + 0.5h), 3.0h) * irisRingM * (half)_GlowStrength * 0.55h;
                    half3 col = texCol * (sh * 0.66h + (half3)mainLight.color * ndl * atten * 0.56h) * totalOcc;
                    col += _CausticColor.rgb * caustic * (0.45h + 0.55h * upperLidShadow);
                    col += (half3)mainLight.color * (catch1 + tearM * 0.45h) + half3(0.86h, 0.92h, 1.0h) * catch2 * 0.55h;
                    col += envRefl * fres * 0.24h * (0.45h + 0.55h * upperLidShadow);

                    #ifdef _ADDITIONAL_LIGHTS
                    uint addCnt = GetAdditionalLightsCount();
                    for (uint ei = 0u; ei < addCnt; ++ei)
                    {
                        Light aL = GetAdditionalLight(ei, IN.posWS);
                        half3 aDir = normalize((half3)aL.direction);
                        half aAtt = (half)(aL.distanceAttenuation * lerp(0.55, aL.shadowAttenuation, 0.65));
                        half aNdl = saturate((dot(N, aDir) + 0.30h) / 1.30h);
                        half aCatch = pow(saturate(dot(N, normalize(aDir + V))), 360.0h) * (half)_GlintIntensity * 0.72h * (1.0h - upperLidMask * 0.68h);
                        col += (texCol * (aNdl * 0.52h * totalOcc) + aCatch) * aAtt * (half3)aL.color;
                    }
                    #endif

                    col = MixFog(col, IN.fogFactor);
                    return half4(col, 1.0h);
                }

                // Phase 4 live gaze saccade + smooth corneal refraction
                float3 irisN = nWS;
                if (_GazeDirWS.w > 0.005 && dot(_GazeDirWS.xyz, _GazeDirWS.xyz) > 0.01)
                {
                    float3 gDir = normalize(_GazeDirWS.xyz);
                    irisN = normalize(lerp(nWS, gDir, saturate(_GazeDirWS.w) * 0.46));
                }

                float ndotv = saturate(dot(nWS, viewWS));
                float irisAlign = saturate(dot(irisN, viewWS));
                // Procedural iris stroma fibers + confident dark pupil + crisp dark outer limbal ring + sclera edge
                float2 cUV = IN.uv - 0.5;
                float ang = atan2(cUV.y, cUV.x);
                float fiber = 0.82 + 0.18 * sin(ang * 22.0 + irisAlign * 14.0) * cos(ang * 13.0 - irisAlign * 9.0);

                float pupil = smoothstep(0.925, 0.980, irisAlign);
                float irisRing = smoothstep(0.56, 0.78, irisAlign) * (1.0 - pupil);
                float limbal = smoothstep(0.52, 0.64, irisAlign) * (1.0 - smoothstep(0.64, 0.76, irisAlign));
                float scleraMask = 1.0 - smoothstep(0.48, 0.64, irisAlign);

                // True world-vertical upper eyelid cast shadow (grounds eye deeply under brow ridge like Wukong V4!)
                half upperLidMask = smoothstep(-0.08h, 0.44h, (half)nWS.y);
                half upperLidShadow = lerp(1.0h, 0.24h, upperLidMask * _EyelidAO);

                // Soft orbital corner darkening + subtle warm sclera vascular edge tint
                half edgeMask = (half)saturate(1.0 - ndotv);
                half socketShadow = lerp(1.0h, 0.56h, smoothstep(0.28h, 0.85h, edgeMask) * _SocketAO);
                half3 scleraCol = lerp(half3(0.78h, 0.75h, 0.72h), half3(0.76h, 0.60h, 0.56h), edgeMask * 0.58h) * (1.0h - (half)_IsBeast * 0.65h);

                // Rich iris color + internal light-scattering caustic on lower opposite iris wall
                float caustic = pow(saturate(dot(reflect(-viewWS, irisN), L) * 0.5 + 0.5), 3.2) * irisRing;
                half3 irisBase = _IrisColor.rgb * (half)fiber;
                irisBase = lerp(irisBase, irisBase * 0.34h, (half)limbal * 0.82h);
                half3 eyeAlbedo = lerp(irisBase, scleraCol, (half)scleraMask);
                eyeAlbedo = lerp(eyeAlbedo, half3(0.008h, 0.006h, 0.006h), (half)pupil);

                half ndl = saturate((dot((half3)nWS, (half3)L) + 0.38h) / 1.38h);
                half3 sh = max(SampleSH((half3)nWS), half3(0.18h, 0.16h, 0.15h));
                half totalOcc = upperLidShadow * socketShadow;

                // Dual wet-cornea catchlight (razor-sharp pinpoint sun glint + secondary sky bounce + lower wet tearline meniscus!)
                float3 hMain = normalize(L + viewWS);
                float glint1 = pow(saturate(dot(nWS, hMain)), 380.0) * _GlintIntensity * (1.0 - (float)upperLidMask * 0.65);
                float3 skyDir = normalize(float3(-L.x * 0.6, 0.72, -L.z * 0.6));
                float glint2 = pow(saturate(dot(nWS, normalize(skyDir + viewWS))), 150.0) * (_GlintIntensity * 0.34);
                half tearMeniscus = smoothstep(-0.14h, -0.44h, (half)nWS.y) * pow(1.0h - (half)ndotv, 2.1h) * _TearLineStrength;

                half rough = 1.0h - _CorneaSmoothness;
                half3 envRefl = GlossyEnvironmentReflection(reflect(-viewWS, nWS), rough, 1.0h);
                half fres = 0.035h + 0.965h * pow(1.0h - (half)ndotv, 4.6h);

                half3 col = eyeAlbedo * (sh * 0.62h + mainLight.color * ndl * 0.58h) * totalOcc;
                col += _CausticColor.rgb * (half)((caustic * 0.82 + _IsBeast * 0.62 * irisRing) * _GlowStrength) * (0.45h + 0.55h * upperLidShadow);
                col += mainLight.color * ((half)glint1 + tearMeniscus * 0.55h) + half3(0.86h, 0.92h, 1.0h) * ((half)glint2 + tearMeniscus * 0.25h);
                col += envRefl * fres * 0.32h * (0.45h + 0.55h * upperLidShadow);

                // Stage 4 Boss/Enemy Heavy Attack Windup Predatory Eye Flash Telegraph!
                if (_AlertGlint > 0.01h)
                {
                    col += _AlertColor.rgb * (_AlertGlint * (half)(0.35 + 0.65 * irisRing) * (0.5h + 0.5h * upperLidShadow));
                }

                col = MixFog(col, IN.fogFactor);
                return half4(col, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex DVert
            #pragma fragment DFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A { float4 p : POSITION; };
            struct V { float4 p : SV_POSITION; };
            V DVert(A IN) { V O; O.p = TransformObjectToHClip(IN.p.xyz); return O; }
            half4 DFrag(V IN) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex DNVert
            #pragma fragment DNFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A { float4 p : POSITION; float3 n : NORMAL; };
            struct V { float4 p : SV_POSITION; half3 n : TEXCOORD0; };
            V DNVert(A IN) { V O; O.p = TransformObjectToHClip(IN.p.xyz); O.n = half3(TransformObjectToWorldNormal(IN.n)); return O; }
            half4 DNFrag(V IN) : SV_Target { return half4(NormalizeNormalPerPixel(IN.n), 0.0h); }
            ENDHLSL
        }
    }
    FallBack Off
}
