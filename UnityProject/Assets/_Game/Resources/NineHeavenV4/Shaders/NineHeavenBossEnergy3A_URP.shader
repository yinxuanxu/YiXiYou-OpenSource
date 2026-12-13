Shader "Zaomeng/NineHeaven/BossEnergy3A_URP"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Flow / Pattern / Relief Texture", 2D) = "white" {}
        [NoScaleOffset] _NoiseTex ("Curl / Turbulence Noise", 2D) = "gray" {}
        _CoreColor ("Core Hot Color (HDR)", Color) = (3.8, 2.4, 0.85, 1.0)
        _MidColor ("Mid Flame / Bronze Gold Color (HDR)", Color) = (2.4, 0.82, 0.10, 1.0)
        _EdgeColor ("Outer Ember / Bronze Shadow Color", Color) = (0.48, 0.14, 0.03, 1.0)
        _Mode ("0=SlashWindShear 1=CastBronzeBell 2=MetallicSpectral 3=ShatteredFissure", Float) = 0
        _ScrollSpeed ("UV Scroll (XY=Main, ZW=Noise)", Vector) = (0.0, -1.6, 0.35, -0.95)
        _DistortAmp ("Curl Distort Amplitude", Range(0, 0.45)) = 0.14
        _FresnelPower ("Fresnel Rim Power", Range(0.5, 6.0)) = 2.6
        _AlphaGain ("Alpha / Opacity Gain", Range(0.0, 3.0)) = 1.0
        _Erode ("Edge Erosion Threshold", Range(0.0, 0.85)) = 0.22
        _SrcBlend ("SrcBlend", Float) = 5
        _DstBlend ("DstBlend", Float) = 1
        _Cull ("Cull", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+16" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        LOD 200
        Cull [_Cull]
        ZWrite Off
        Blend [_SrcBlend] [_DstBlend]

        Pass
        {
            Name "BossEnergy3A"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);  SAMPLER(sampler_MainTex);
            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor;
                half4 _MidColor;
                half4 _EdgeColor;
                float _Mode;
                float4 _ScrollSpeed;
                float _DistortAmp;
                float _FresnelPower;
                float _AlphaGain;
                float _Erode;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float3 posWS       : TEXCOORD1;
                float3 normalWS    : TEXCOORD2;
                half4  color       : COLOR;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionHCS = TransformWorldToHClip(posWS);
                OUT.posWS = posWS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN, half facing : VFACE) : SV_Target
            {
                float t = _Time.y;
                float3 N = normalize(IN.normalWS) * (facing >= 0 ? 1.0 : -1.0);
                float3 V = normalize(GetWorldSpaceViewDir(IN.posWS));
                float ndv = saturate(abs(dot(N, V)));
                float fres = pow(1.0 - ndv, _FresnelPower);

                float2 nUv1 = IN.uv * 2.4 + _ScrollSpeed.zw * t;
                float2 nUv2 = IN.uv * 5.2 - _ScrollSpeed.zw * (t * 0.68) + float2(0.37, 0.61);
                float n1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, nUv1).r;
                float n2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, nUv2).g;
                float turb = n1 * 0.62 + n2 * 0.38;

                // MODE 0: Swept Dark-Mythical Calligraphy Wind-Shear & Forged-Ember Crescent Slash (Broken organic brush filaments, ZERO neon lightsaber bar!)
                if (_Mode < 0.5)
                {
                    float2 dUv = IN.uv + float2((n1 - 0.5) * _DistortAmp, (n2 - 0.5) * _DistortAmp * 1.35);
                    float pat = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, dUv + float2(_ScrollSpeed.x * t, 0.0)).r;
                    float arcFade = smoothstep(0.0, 0.28, IN.uv.x) * smoothstep(1.0, 0.72, IN.uv.x);
                    // Organic curl-broken leading wind-ember filament (never an unbroken uniform laser strip!)
                    float warpY = IN.uv.y + (turb - 0.5) * 0.12;
                    float razorSpine = exp(-pow((warpY - 0.87) / 0.068, 2.0)) * (0.48 + 0.72 * pat);
                    float shearThreads = smoothstep(_Erode, _Erode + 0.46, IN.uv.y * 0.58 + pat * turb * 0.78) * smoothstep(0.05, 0.58, IN.uv.y);
                    float mask = saturate(arcFade * max(razorSpine * 0.88, shearThreads * 0.68) * IN.color.a);

                    float heat = saturate(razorSpine * 0.96 + pat * turb * 0.36);
                    half3 col = lerp(_EdgeColor.rgb, _MidColor.rgb, smoothstep(0.18, 0.66, heat));
                    col = lerp(col, _CoreColor.rgb, smoothstep(0.74, 0.99, heat));
                    float alpha = saturate(mask * _AlphaGain);
                    return half4(col * alpha, alpha);
                }

                // MODE 1: Authentic Heavy Dark-Patina Cast-Bronze Ancient Temple Bell Sanctuary (金钟罩 · Tang Relief Bands + Subtle Golden Rim, ZERO neon lampshade!)
                if (_Mode < 1.5)
                {
                    float2 rUv = float2(IN.uv.x * 2.0, IN.uv.y);
                    half3 bellTex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, rUv).rgb;
                    float relief = bellTex.r;
                    float patina = bellTex.g;
                    float studHi = bellTex.b;
                    float breath = 0.90 + 0.10 * sin(IN.posWS.y * 1.6 - t * 2.2);

                    float3 L = normalize(float3(0.45, 0.78, -0.42));
                    float ndl = saturate(dot(N, L) * 0.5 + 0.5);
                    float spec = pow(saturate(dot(N, normalize(L + V))), 28.0) * (0.30 + 0.70 * relief);

                    // Heavy tarnished ancient temple bronze (dark grounded value so it sits naturally in dark-mythical world)
                    half3 bronzeBody = lerp(half3(0.065, 0.042, 0.018), half3(0.24, 0.155, 0.060), patina * 0.55 + ndl * 0.45);
                    half3 studGold = lerp(_MidColor.rgb * 0.58, _CoreColor.rgb * 0.72, studHi);
                    float rim = saturate(fres * 1.22);
                    float baseWeight = smoothstep(0.22, 0.02, IN.uv.y) * 0.35;

                    half3 col = lerp(bronzeBody, studGold, saturate(relief * 0.46 + spec * 0.52));
                    col += _MidColor.rgb * (rim * 0.56 + baseWeight * 0.34) * breath;
                    col += _CoreColor.rgb * (pow(rim, 2.5) * 0.46 + studHi * rim * 0.34) * breath;
                    float alpha = saturate((0.18 + relief * 0.18 + rim * 0.56 + baseWeight * 0.24) * _AlphaGain);
                    return half4(col, alpha);
                }

                // MODE 2: Heavy Sculpted Dark-Steel & Molten-Edge 30k Spectral Weapons + Sun-Wheel Bronze Halo!
                if (_Mode < 2.5)
                {
                    float3 L = normalize(float3(0.42, 0.75, -0.50));
                    float ndl = saturate(dot(N, L) * 0.5 + 0.5);
                    float spec = pow(saturate(dot(N, normalize(L + V))), 32.0);
                    float3 wPos = IN.posWS * 0.90;
                    float flow = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, wPos.xy * 0.60 + float2(0.0, -t * 0.38)).r;
                    float flow2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, wPos.zy * 0.85 + float2(t * 0.22, -t * 0.30)).g;
                    float vein = smoothstep(0.62, 0.90, flow * 0.58 + flow2 * 0.42);

                    // Real hammered antique-bronze & blackened-steel metallic core (NEVER flat brown silhouette!)
                    half3 darkMetal = lerp(half3(0.11, 0.085, 0.065), half3(0.38, 0.28, 0.14), ndl * 0.72 + spec * 0.85);
                    float edgeHot = saturate(fres * 1.30 + vein * 0.48);
                    half3 col = darkMetal + _EdgeColor.rgb * (edgeHot * 0.85);
                    col += _MidColor.rgb * smoothstep(0.38, 0.86, edgeHot) * 0.95;
                    col += _CoreColor.rgb * (pow(fres, 2.6) * 0.72 + spec * 0.38 + vein * 0.32);
                    float alpha = saturate((0.76 + fres * 0.24) * _AlphaGain);
                    return half4(col, alpha);
                }

                // MODE 3: Real Shattered Charred-Earth Radial Magma Fissure Crater (Soft radial feather into floor, ZERO pasted yellow spiderweb!)
                {
                    float radDist = length(IN.uv - float2(0.5, 0.5));
                    float radialSoft = smoothstep(0.49, 0.14, radDist);
                    float coreSoft   = smoothstep(0.42, 0.06, radDist);
                    half3 fis = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv + (turb - 0.5) * _DistortAmp * 0.14).rgb;
                    float crack = fis.r * radialSoft;
                    float scorch = fis.g * radialSoft;
                    float hotCore = fis.b * coreSoft;

                    // Dark charred volcanic stone bed with razor-fine hairline shattered ember cracks (ZERO thick neon-red spokes!)
                    half3 charCol = half3(0.028, 0.024, 0.022);
                    float fineCrack = smoothstep(0.28, 0.68, crack);
                    float fineHot   = smoothstep(0.46, 0.92, hotCore * (0.72 + 0.38 * turb));
                    half3 magmaCol = lerp(_EdgeColor.rgb, _MidColor.rgb, fineCrack);
                    magmaCol = lerp(magmaCol, _CoreColor.rgb, fineHot);
                    half3 col = lerp(charCol, magmaCol, fineCrack * 0.92);
                    float alpha = saturate(max(scorch * 0.86, fineCrack * 0.90) * radialSoft * _AlphaGain);
                    return half4(col, alpha);
                }
            }
            ENDHLSL
        }
    }
    FallBack Off
}
