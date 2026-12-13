Shader "Custom/VFX3A/RuyiFlameShell"
{
    Properties
    {
        _MainTex ("Seamless Flame Turbulence Texture", 2D) = "white" {}
        [HDR] _FlameOuter ("Deep Fiery Vermilion-Red Edge", Color) = (2.25, 0.14, 0.006, 1.0)
        [HDR] _FlameMid ("Saturated Molten Amber-Orange Body", Color) = (3.15, 0.72, 0.022, 1.0)
        [HDR] _FlameCore ("Razor Incandescent White-Gold Vein (<10%)", Color) = (4.85, 3.15, 0.92, 1.0)
        _SmokeRootColor ("Whisper Upper Tip Heat-Soot", Color) = (0.060, 0.028, 0.022, 1.0)
        _ScrollSpeed ("Upward Buoyancy Flow Speed", Float) = 3.2
        _Opacity ("Master Flame Opacity", Range(0.0, 1.5)) = 0.92
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent+11"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }

        // V14 FIX: Cull Back + Premultiplied Alpha prevents front+back additive whiteout blowout so flames retain rich fiery vermilion/molten-amber saturation!
        Blend One OneMinusSrcAlpha
        Cull Back
        ZWrite Off
        ZTest LEqual

        Pass
        {
            Name "RuyiV15DaylightSaturatedLickingFlames"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _FlameOuter;
                half4 _FlameMid;
                half4 _FlameCore;
                half4 _SmokeRootColor;
                float _ScrollSpeed;
                float _Opacity;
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
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                half4  color      : COLOR;
            };

            float Hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            // FIX #4: True 3D seamless cylindrical noise (ZERO cos(ang) polar mirror seam!)
            float Noise3D(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                float3 u = f * f * (3.0 - 2.0 * f);
                float n000 = Hash31(i + float3(0, 0, 0));
                float n100 = Hash31(i + float3(1, 0, 0));
                float n010 = Hash31(i + float3(0, 1, 0));
                float n110 = Hash31(i + float3(1, 1, 0));
                float n001 = Hash31(i + float3(0, 0, 1));
                float n101 = Hash31(i + float3(1, 0, 1));
                float n011 = Hash31(i + float3(0, 1, 1));
                float n111 = Hash31(i + float3(1, 1, 1));
                float nx00 = lerp(n000, n100, u.x);
                float nx10 = lerp(n010, n110, u.x);
                float nx01 = lerp(n001, n101, u.x);
                float nx11 = lerp(n011, n111, u.x);
                return lerp(lerp(nx00, nx10, u.y), lerp(nx01, nx11, u.y), u.z);
            }

            float CurlFlame3D(float3 p)
            {
                float3 q = float3(
                    Noise3D(p * 0.9 + float3(1.7, 4.3, 2.5)),
                    Noise3D(p * 0.9 + float3(6.2, 2.1, 7.8)),
                    Noise3D(p * 0.9 + float3(3.5, 8.4, 1.9))
                ) - 0.5;
                float3 wp = p + q * 1.45;
                return Noise3D(wp) * 0.52
                     + Noise3D(wp * 2.15 + float3(3.7, 7.1, 4.2)) * 0.30
                     + Noise3D(wp * 4.40 + float3(9.1, 2.5, 6.8)) * 0.18;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                // Wild asymmetric 1.5x-2.4x roaring upward-whipping flame tongues (NOT a tight 4px serrated neon pipe!)
                float3 pos = IN.positionOS.xyz;
                float3 nrm = normalize(IN.normalOS);
                float ang = IN.uv.x * 6.2831853;
                float t = _Time.y * _ScrollSpeed;
                float3 cylP = float3(cos(ang) * 1.45, sin(ang) * 1.45, IN.uv.y * 4.6 - t * 0.88);
                float tongue = CurlFlame3D(cylP);
                float tongueVar = CurlFlame3D(float3(cos(ang) * 2.4 + 5.3, sin(ang) * 2.4 - 2.1, IN.uv.y * 2.8 - t * 0.55));
                float asymWhip = pow(saturate(tongue * (0.45 + 0.85 * tongueVar)), 2.25);
                // Pure object-XZ radial extrusion (NEVER IN.normalOS!) with sharp tapered flame-lick peaks & tight 0.004m troughs in between!
                float3 radDir = normalize(float3(IN.positionOS.x, 0.0, IN.positionOS.z) + float3(1e-5, 0.0, 0.0));
                float expand = (0.004 + asymWhip * 0.068) * smoothstep(0.0, 0.09, IN.uv.y) * (1.0 - smoothstep(0.86, 1.0, IN.uv.y));
                pos += radDir * expand;

                VertexPositionInputs vPos = GetVertexPositionInputs(pos);
                VertexNormalInputs vNrm = GetVertexNormalInputs(nrm);
                OUT.positionCS = vPos.positionCS;
                OUT.positionWS = vPos.positionWS;
                OUT.normalWS = normalize(vNrm.normalWS);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 nWS = normalize(IN.normalWS);
                float3 vWS = normalize(GetWorldSpaceViewDir(IN.positionWS));
                half ndotv = saturate(abs(dot(nWS, vWS)));

                float ang = IN.uv.x * 6.2831853;
                float t = _Time.y * _ScrollSpeed;
                half4 texA = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, float2(IN.uv.x * 2.0, IN.uv.y * 4.5 - t * 0.38));
                float3 cyl1 = float3(cos(ang) * 2.0, sin(ang) * 2.0, IN.uv.y * 8.5 - t);
                float3 cyl2 = float3(cos(ang) * 3.4 + 4.1, sin(ang) * 3.4 - 2.3, IN.uv.y * 15.0 - t * 1.45);
                float curl1 = CurlFlame3D(cyl1);
                float curl2 = CurlFlame3D(cyl2) * 0.65 + texA.b * 0.35;

                // V14 FIX: Replace regular sine-wave ladder pods with irregular domain-warped vertical flame licks + ultra-restrained whisper tip-smoke (ref_pili over snow!)
                half edgeSoft = smoothstep(0.42, 0.88, ndotv) * (0.48 + 0.52 * curl1);
                half smokeEdgeSoft = smoothstep(0.50, 0.92, ndotv) * smoothstep(0.24, 0.70, curl1);
                half limbWeight = 0.88 + 0.06 * (1.0 - ndotv);

                float3 lickP1 = float3(cos(ang) * 1.55 + (curl1 - 0.5) * 1.4, sin(ang) * 1.55 + (curl2 - 0.5) * 1.4, IN.uv.y * 5.6 - t * 1.15);
                float3 lickP2 = float3(cos(ang) * 2.80 - 3.7, sin(ang) * 2.80 + 2.4, IN.uv.y * 9.8 - t * 1.55);
                float wildLick1 = pow(saturate(CurlFlame3D(lickP1) * 1.18), 2.15);
                float wildLick2 = pow(saturate(CurlFlame3D(lickP2) * 1.12), 2.55);
                float tongueCell = smoothstep(0.30, 0.78, CurlFlame3D(float3(cos(ang) * 1.15 + 2.1, sin(ang) * 1.15 - 1.4, IN.uv.y * 3.4 - t * 0.68)));

                float field = saturate((wildLick1 * 0.72 + wildLick2 * 0.44) * (0.34 + 0.92 * curl1) * (0.26 + 0.88 * tongueCell) + curl2 * 0.14);
                float endTaper = smoothstep(0.01, 0.08, IN.uv.y) * (1.0 - smoothstep(0.86, 0.99, IN.uv.y));

                float tipDetail = field + (curl2 - 0.5) * 0.30;
                // V15 FIX: Fade tip-smoke strictly to 0 above uv.y > 0.72 (ZERO grey-brown smudge against D2 bright alpine sky!)
                float upperSkySmokeKill = 1.0 - smoothstep(0.52, 0.72, IN.uv.y);
                float smokeMask = smoothstep(0.42, 0.75, field) * (1.0 - smoothstep(0.62, 0.80, tipDetail)) * smokeEdgeSoft * limbWeight * endTaper * upperSkySmokeKill * _Opacity * IN.color.a;
                float fireMask  = smoothstep(0.44, 0.76, tipDetail) * edgeSoft * limbWeight * endTaper * _Opacity * IN.color.a;
                if (smokeMask + fireMask < 0.006) discard;

                // Saturated fiery vermilion -> molten amber body with razor <10% incandescent white-gold core (ZERO 60% pale whiteout!)
                half heat = saturate(tipDetail * 1.02);
                half3 fireCol = lerp(_FlameOuter.rgb, _FlameMid.rgb, smoothstep(0.42, 0.82, heat));
                fireCol = lerp(fireCol, _FlameCore.rgb, smoothstep(0.91, 0.99, heat));

                // V15 FIX: Optical premultiplied opacity 0.68*fireMask blocks bright daylight snow bleed-through so flames stay fiercely orange-gold (NEVER pastel peach/pink)!
                half outAlpha = saturate(smokeMask * 0.06 + fireMask * 0.68);
                half3 outRgb = _SmokeRootColor.rgb * (smokeMask * 0.06) + fireCol * fireMask;
                return half4(outRgb, outAlpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
