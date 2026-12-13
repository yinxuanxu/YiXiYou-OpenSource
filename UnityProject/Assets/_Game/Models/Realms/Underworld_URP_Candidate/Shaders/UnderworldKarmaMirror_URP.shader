Shader "Zaomeng/Underworld/KarmaMirror_URP"
{
    Properties
    {
        _BaseColor ("Obsidian Mirror Core", Color) = (0.015, 0.048, 0.072, 1)
        _SwirlColor ("Spectral Yin-Mist Tint", Color) = (0.18, 0.72, 0.84, 1)
        _RimColor ("Ancient Bronze-Jade Rim", Color) = (0.48, 0.62, 0.54, 1)
        _BumpMap ("Hammered Bronze Micro-Bump", 2D) = "bump" {}
        _BumpScale ("Micro-Ripple", Range(0, 0.5)) = 0.08
        _SwirlStrength ("Yin-Mist Glow", Range(0, 3.0)) = 1.75
        _MirrorCenterWS ("World Disc Center", Vector) = (12.55, -29.66, -121.50, 0)
        _MirrorAxisU ("World Disc Axis U", Vector) = (0, 0, 1, 0)
        _MirrorAxisV ("World Disc Axis V", Vector) = (0, 1, 0, 0)
        _MirrorRadiusWS ("World Disc Radius", Range(0.1, 6.0)) = 0.85
    }
    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
        }
        LOD 300
        Cull Off

        Pass
        {
            Name "KarmaMirrorURP"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _SwirlColor;
                float4 _RimColor;
                float4 _BumpMap_ST;
                float _BumpScale;
                float _SwirlStrength;
                float4 _MirrorCenterWS;
                float4 _MirrorAxisU;
                float4 _MirrorAxisV;
                float _MirrorRadiusWS;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 posWS      : TEXCOORD0;
                float3 normWS     : TEXCOORD1;
                float4 tangWS     : TEXCOORD2;
                float2 uv         : TEXCOORD3;
                float2 uvRaw      : TEXCOORD4;
                float3 posOS      : TEXCOORD5;
                float  fogFactor  : TEXCOORD6;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs vp = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs vn = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);
                OUT.positionCS = vp.positionCS;
                OUT.posWS = vp.positionWS;
                OUT.normWS = vn.normalWS;
                OUT.tangWS = float4(vn.tangentWS, IN.tangentOS.w);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BumpMap);
                OUT.uvRaw = IN.uv;
                OUT.posOS = IN.positionOS.xyz;
                OUT.fogFactor = ComputeFogFactor(vp.positionCS.z);
                return OUT;
            }

            float hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float noise2(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash21(i), hash21(i + float2(1, 0)), f.x),
                            lerp(hash21(i + float2(0, 1)), hash21(i + float2(1, 1)), f.x), f.y);
            }

            float fbm(float2 p)
            {
                float v = 0.0, a = 0.5;
                for (int k = 0; k < 5; k++)
                {
                    v += a * noise2(p);
                    p = p * 2.04 + float2(13.7, 7.3);
                    a *= 0.5;
                }
                return v;
            }

            half4 frag(Varyings IN, half facing : VFACE) : SV_Target
            {
                float3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv * 1.4), _BumpScale);
                float3 N = normalize(IN.normWS) * (facing < 0 ? -1.0 : 1.0);
                float3 T = normalize(IN.tangWS.xyz);
                float3 B = cross(N, T) * IN.tangWS.w;
                float3 nWS = normalize(nTS.x * T + nTS.y * B + nTS.z * N);
                float3 V = normalize(GetCameraPositionWS() - IN.posWS);

                // 100% scale-invariant World-Space centered disc coordinates (immune to 100x cm FBX scale & UV-less legacy mirror!)
                float3 relWS = IN.posWS - _MirrorCenterWS.xyz;
                float invRad = 1.0 / max(0.1, _MirrorRadiusWS);
                float2 cWS = float2(dot(relWS, _MirrorAxisU.xyz), dot(relWS, _MirrorAxisV.xyz)) * invRad;
                float2 c = cWS;
                float rad = saturate(length(c));
                float ang = atan2(c.y, c.x);
                float t = _Time.y * 0.24 + 1.35; // non-zero resting phase even at t=0 EditMode captures!

                // Subtle view-dependent parallax depth into the mystic obsidian pool (makes mirror feel bottomless!)
                float3 vTS = float3(dot(V, _MirrorAxisU.xyz), dot(V, _MirrorAxisV.xyz), max(0.35, abs(dot(V, N))));
                float2 parallaxShift = (vTS.xy / vTS.z) * 0.12;

                // Layer 1: Distinct multi-arm rotating cyan-jade karma vortex (domain-warped FBM spiral!)
                float swirl1 = ang + rad * 5.2 - t * 0.85;
                float2 p1 = float2(cos(swirl1), sin(swirl1)) * (rad * 2.45) + parallaxShift * 0.6;
                float w1 = fbm(p1 + float2(t * 0.25, -t * 0.18));
                float w2 = fbm(p1 * 1.85 + float2(w1 * 2.1 - t * 0.15, -w1 * 1.6 + t * 0.12));

                // Distinct 3-arm logarithmic spiral veil so the vortex reads unmistakably at 1080p!
                float armWave = 0.5 + 0.5 * sin(ang * 3.0 + rad * 7.8 - t * 1.15 + w1 * 3.4);
                float spiralArms = pow(armWave, 2.2) * smoothstep(0.96, 0.22, rad) * smoothstep(0.06, 0.28, rad);

                // Layer 2: Deeper counter-drifting cold phantom mist wisps (gives real layered 3D mirror depth!)
                float swirl2 = ang - rad * 3.0 + t * 0.42;
                float2 p2 = float2(cos(swirl2), sin(swirl2)) * (rad * 3.25) + parallaxShift * 1.35;
                float deepMist = fbm(p2 + float2(-w2 * 1.3, w1 * 1.2));

                // Organic curved spiral ribbons fading softly toward the aged bronze rim
                float innerMask = smoothstep(0.96, 0.14, rad);
                float spiralFilaments = smoothstep(0.34, 0.76, w2) * innerMask;
                float deepWisps = smoothstep(0.40, 0.80, deepMist) * smoothstep(0.92, 0.08, rad);

                // Quiet mystical abyssal center pull (dark ink-obsidian vortex eye ringed by luminous jade karma aura, ZERO lightbulb dot!)
                float eyeRing = exp(-pow((rad - 0.36) * 3.4, 2.0)) * (0.42 + 0.58 * w1);
                float outerAura = exp(-pow((rad - 0.66) * 4.2, 2.0)) * (0.35 + 0.65 * w2);
                float abyssCore = smoothstep(0.0, 0.30, rad);

                // Subtle drifting spirit motes suspended inside the dark karma pool
                float2 moteUV = (c + parallaxShift * 0.5) * 6.5 + float2(t * 0.15, -t * 0.32);
                float moteCell = hash21(floor(moteUV));
                float moteDist = length(frac(moteUV) - 0.5);
                float spiritMotes = step(0.84, moteCell) * smoothstep(0.20, 0.02, moteDist) * innerMask * (0.65 + 0.35 * sin(t * 4.0 + moteCell * 30.0));

                // Soft tarnished ancient bronze-verdigris bevel reflection strictly along outer frame edge (ZERO sharp point-light circular blob!)
                float rimBand = smoothstep(0.74, 0.96, rad);
                float fresnel = pow(1.0 - saturate(dot(nWS, V)), 3.2);
                float breathe = 0.92 + 0.08 * sin(_Time.y * 1.15);

                // Compose deep ancient obsidian mirror lighting directly (eliminates harsh GGX circular point-light glare!)
                float3 basePool = lerp(_BaseColor.rgb * 0.28, _BaseColor.rgb * 1.15, abyssCore);
                float3 deepCyan = _SwirlColor.rgb * float3(0.48, 0.88, 1.00);
                float3 paleJade = lerp(_SwirlColor.rgb, float3(0.76, 0.98, 0.94), 0.50);

                float3 mistCol = deepCyan * (deepWisps * 0.45 + spiralFilaments * 0.42 + spiralArms * 0.72)
                               + paleJade * (eyeRing * 0.58 + outerAura * 0.28 + spiritMotes * 0.85);

                // Very soft directional/ambient shading on tarnished mirror surface (NO intense point-light dot!)
                float3 bakedGI = SampleSH(nWS);
                Light mainLight = GetMainLight();
                float softDiff = saturate(dot(nWS, mainLight.direction) * 0.5 + 0.5) * 0.14;
                float3 bronzeEdgeSheen = _RimColor.rgb * (rimBand * (0.18 + 0.24 * w1) + fresnel * 0.26);

                float3 finalCol = basePool * (0.55 + bakedGI * 0.35 + mainLight.color * softDiff)
                                + mistCol * (_SwirlStrength * 0.62 * breathe)
                                + bronzeEdgeSheen;

                finalCol = MixFog(finalCol, IN.fogFactor);
                return half4(finalCol, 1.0);
            }
            ENDHLSL
        }
    }
}
