Shader "Zaomeng/NineHeaven/SoftCloudSea_URP"
{
    Properties
    {
        _CrestColor ("Cloud Crest Color", Color) = (0.96, 0.98, 1.00, 1)
        _ShadowColor ("Cloud Trough Color", Color) = (0.54, 0.64, 0.76, 1)
        _Scale ("Noise Scale", Range(0.005, 0.08)) = 0.015
        _Speed ("Drift Speed", Range(0.0, 0.08)) = 0.014
        _Density ("Cloud Density", Range(0.2, 1.2)) = 0.90
        _NearFade ("Camera Near Fade", Range(5, 60)) = 18
        _FarFade ("Camera Far Fade", Range(150, 1200)) = 820
        _Opacity ("Overall Opacity", Range(0.1, 1.0)) = 0.94
        _SoftDepthFade ("Cliff Depth Soft Engulf Fade (m)", Range(2.0, 45.0)) = 18.0
        _ParallaxDepth ("3D Cloud Crest Parallax Depth", Range(0.0, 2.5)) = 0.85
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent-15"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "SoftCloudSea"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _CrestColor;
                float4 _ShadowColor;
                float _Scale;
                float _Speed;
                float _Density;
                float _NearFade;
                float _FarFade;
                float _Opacity;
                float _SoftDepthFade;
                float _ParallaxDepth;
            CBUFFER_END

            float  _NH_TOD_Active;
            float4 _NH_TOD_CloudSeaCrest;
            float4 _NH_TOD_CloudSeaShadow;

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float4 screenPos : TEXCOORD2;
                float fogCoord : TEXCOORD3;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posIn = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = posIn.positionCS;
                OUT.positionWS = posIn.positionWS;
                OUT.uv = IN.uv;
                OUT.screenPos = ComputeScreenPos(posIn.positionCS);
                OUT.fogCoord = ComputeFogFactor(posIn.positionCS.z);
                return OUT;
            }

            float Hash(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.5);
                return frac(p.x * p.y);
            }

            float Noise(float2 p)
            {
                float2 q = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(q), Hash(q + float2(1, 0)), f.x),
                            lerp(Hash(q + float2(0, 1)), Hash(q + float2(1, 1)), f.x), f.y);
            }

            float Fbm(float2 p)
            {
                float n = 0.0, a = 0.54;
                [unroll]
                for (int j = 0; j < 5; j++)
                {
                    n += a * Noise(p);
                    p = p * 2.04 + float2(7.1, 3.3);
                    a *= 0.48;
                }
                return n;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float3 toCam = _WorldSpaceCameraPos - IN.positionWS;
                float dist = length(toCam);
                float3 viewDir = toCam / max(dist, 1e-4);

                // 2-Layer 3D View-Parallax Billowing (real bumpy volumetric cloud tops as camera moves!)
                float2 pBase = IN.positionWS.xz * _Scale + float2(_Time.y * _Speed, IN.positionWS.y * 0.14);
                float2 parallaxShift = (viewDir.xz / (abs(viewDir.y) + 0.35)) * (_ParallaxDepth * 0.18);
                float nBase = Fbm(pBase);
                float nUpper = Fbm((pBase + parallaxShift) * 1.48 - float2(_Time.y * _Speed * 0.65, 4.2));
                float nFine = Noise(pBase * 3.8 + float2(_Time.y * _Speed * 1.3, -2.7));
                float combined = nBase * 0.52 + nUpper * 0.36 + nFine * 0.12;

                // Directional Sun Self-Shadowing & Mie Forward Silver-Lining across billowing ridges
                Light mainLight = GetMainLight();
                float2 sunStep = mainLight.direction.xz * 0.22;
                float nTowardSun = Fbm(pBase + parallaxShift * 0.7 + sunStep);
                float ridgeSlope = saturate((combined - nTowardSun) * 3.4 + 0.52);
                float sunFwd = pow(saturate(dot(-viewDir, mainLight.direction) * 0.5 + 0.5), 3.6);

                // Camera-Depth Soft Cliff Intersection + View-Grazing Fade (zero sharp horizontal knife-cut across bridge piers!)
                float2 screenUV = IN.screenPos.xy / max(IN.screenPos.w, 1e-5);
                float rawDepth = SampleSceneDepth(screenUV);
                float sceneZ = LinearEyeDepth(rawDepth, _ZBufferParams);
                float partZ = LinearEyeDepth(IN.positionCS.z, _ZBufferParams);
                #if UNITY_REVERSED_Z
                    bool isSky = (rawDepth <= 0.00001);
                #else
                    bool isSky = (rawDepth >= 0.99999);
                #endif
                float depthSoft = isSky ? 1.0 : smoothstep(0.0, 1.0, saturate((sceneZ - partZ) / max(14.0, _SoftDepthFade * 3.1)));
                float grazFade = smoothstep(0.04, 0.28, abs(viewDir.y));

                float2 edge = abs(IN.uv - 0.5) * 2.0;
                float edgeFade = 1.0 - smoothstep(0.56, 1.0, max(edge.x, edge.y));
                float camFade = smoothstep(_NearFade, _NearFade * 2.4, dist) * (1.0 - smoothstep(_FarFade * 0.62, _FarFade, dist));

                float puffMask = smoothstep(0.22, 0.74, combined * _Density);
                float alpha = puffMask * edgeFade * camFade * depthSoft * grazFade * _Opacity;
                float3 sunChroma = mainLight.color / max(1.0, max(mainLight.color.r, max(mainLight.color.g, mainLight.color.b)));
                float todW = saturate(_NH_TOD_Active);
                float3 baseCrest = lerp(_CrestColor.rgb, _NH_TOD_CloudSeaCrest.rgb, todW);
                float3 baseShadow = lerp(_ShadowColor.rgb, _NH_TOD_CloudSeaShadow.rgb, todW);
                float3 litCrest = baseCrest * lerp(float3(1.0, 1.0, 1.0), sunChroma, 0.35);
                // V38.8 FIX: Brighten thin wispy outer edges so clouds NEVER draw dark grey/purple silhouette contour borders!
                float wispyEdge = 1.0 - smoothstep(0.15, 0.72, puffMask);
                float3 softTrough = lerp(baseShadow, litCrest * 0.94, 0.35 + wispyEdge * 0.58);
                float3 col = lerp(softTrough, litCrest, saturate(combined * 0.85 + ridgeSlope * 0.45));
                col += sunChroma * (sunFwd * smoothstep(0.32, 0.85, combined) * 0.18);

                col = MixFog(col, InitializeInputDataFog(float4(IN.positionWS, 1.0), IN.fogCoord));
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
