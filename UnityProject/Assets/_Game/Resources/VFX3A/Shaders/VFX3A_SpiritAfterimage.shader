Shader "Custom/VFX3A/SpiritAfterimage"
{
    Properties
    {
        [HDR] _RimTightColor ("Crisp Bronze-Gold Grazing Hero Rim", Color) = (3.85, 2.55, 0.88, 1.0)
        [HDR] _RimSoftColor ("Warm Molten-Bronze Armor Highlight", Color) = (1.60, 0.92, 0.28, 1.0)
        _CoreSmokeColor ("Translucent Smoky Bronze-Umber Veil", Color) = (0.30, 0.19, 0.09, 1.0)
        [HDR] _BurnCoreColor ("Wind-Sheared Golden Incense Filament", Color) = (3.95, 2.35, 0.68, 1.0)
        [HDR] _BurnOuterColor ("Smoky Bronze Tail", Color) = (0.44, 0.22, 0.08, 1.0)
        _WindDirWS ("World-Space Wind/Dodge Shear Vector", Vector) = (1.0, 0.55, 0.0, 0.0)
        _Dissolve01 ("Wind-Shear Vaporize Progress (0..1)", Range(0.0, 1.0)) = 0.0
        _Opacity ("Master Opacity", Range(0.0, 1.2)) = 0.90
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent+14"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        Cull Back
        ZWrite Off
        ZTest LEqual

        Pass
        {
            Name "SpiritAfterimageV12SculptedIncense"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _RimTightColor;
                half4 _RimSoftColor;
                half4 _CoreSmokeColor;
                half4 _BurnCoreColor;
                half4 _BurnOuterColor;
                float4 _WindDirWS;
                float _Dissolve01;
                float _Opacity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float3 posOS      : TEXCOORD2;
                half4  color      : COLOR;
            };

            float Hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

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

            float WindShearFbm(float3 p)
            {
                float3 q = float3(
                    Noise3D(p * 0.85 + float3(2.1, 5.7, 1.3)),
                    Noise3D(p * 0.85 + float3(7.4, 1.9, 6.2)),
                    Noise3D(p * 0.85 + float3(4.3, 8.1, 3.8))
                ) - 0.5;
                float3 wp = p + q * 1.25;
                return 0.52 * Noise3D(wp) + 0.30 * Noise3D(wp * 2.1 + float3(3.1, 6.4, 2.7)) + 0.18 * Noise3D(wp * 4.2);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 nrmWS = TransformObjectToWorldNormal(IN.normalOS);

                // World-space pose-invariant directional wind-shear curl extrusion
                float disp = _Dissolve01 * _Dissolve01;
                float n1 = Noise3D(posWS * 3.8 + float3(-_Time.y * 2.4, -_Time.y * 1.4, 0.0)) - 0.5;
                float n2 = Noise3D(posWS * 3.8 + float3(5.1, -_Time.y * 1.9, 2.7)) - 0.5;
                float3 windDir = dot(_WindDirWS.xyz, _WindDirWS.xyz) > 1e-4 ? normalize(_WindDirWS.xyz) : float3(0.88, 0.48, 0.0);
                posWS += nrmWS * (disp * 0.025 + n1 * disp * 0.048);
                posWS += windDir * (disp * (0.38 + 0.18 * n1)) + float3(0.0, disp * 0.10 * n2, 0.0);

                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = normalize(nrmWS);
                OUT.posOS = IN.positionOS.xyz;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 nWS = normalize(IN.normalWS);
                float3 vWS = normalize(GetWorldSpaceViewDir(IN.positionWS));
                half ndotv = clamp(abs(dot(nWS, vWS)), 0.28, 1.0);
                half clothMask = lerp(0.42, 1.0, saturate(IN.color.r));

                float3 windDir = dot(_WindDirWS.xyz, _WindDirWS.xyz) > 1e-4 ? normalize(_WindDirWS.xyz) : float3(0.88, 0.48, 0.0);
                float3 windRight = normalize(cross(float3(0.0, 1.0, 0.0), windDir) + float3(0.0, 0.0, 1e-4));
                float wAlong = dot(IN.positionWS, windDir);
                float wCross = dot(IN.positionWS, windRight);
                float3 flowP = float3(wAlong * 2.0 - _Dissolve01 * 3.0, IN.positionWS.y * 3.6 - _Dissolve01 * 1.8, wCross * 2.6);
                float vapor = WindShearFbm(flowP);
                float streak = WindShearFbm(float3(wAlong * 1.5 - _Dissolve01 * 3.6, IN.positionWS.y * 5.4 - _Dissolve01 * 2.2, wCross * 2.8) + float3(3.7, 1.9, 6.1));
                // V12: High-freq anisotropic curling sandalwood filament detail for t=0.74 dissolution + low-freq smooth patina (kills t=0.03 pinprick stipple!)
                float incenseCurl = WindShearFbm(float3(wAlong * 1.3 - _Dissolve01 * 4.4, IN.positionWS.y * 9.2 - _Dissolve01 * 2.8, wCross * 5.6) + float3(8.3, 4.1, 2.5));
                float bronzePatina = 0.74 + 0.26 * Noise3D(IN.positionWS * 4.8);

                half keySpec = pow(saturate(dot(nWS, normalize(float3(0.45, 0.72, 0.52)))), 3.0) * bronzePatina * clothMask;
                half rawRimT = pow(1.0 - ndotv, 3.0) * (0.64 + 0.44 * streak) * clothMask;
                half rimTight = rawRimT / (1.0 + rawRimT * 0.50);
                half rimSoft  = pow(1.0 - ndotv, 1.75) * (0.56 + 0.44 * vapor) * (0.55 + 0.45 * clothMask);

                // Strictly reaches 0.0 at _Dissolve01 == 1.0 (ZERO pop-off on destroy!)
                float evapField = vapor * 0.56 + streak * 0.24 + incenseCurl * 0.20;
                float evapMask = smoothstep(_Dissolve01 * 0.92 - 0.24, _Dissolve01 * 0.92 + 0.34, evapField);
                float globalFade = pow(saturate(1.0 - _Dissolve01), 1.05);

                float wispFront = smoothstep(0.06, 0.46, evapMask) * (1.0 - smoothstep(0.46, 0.94, evapMask)) * smoothstep(0.06, 0.26, _Dissolve01);
                float curlFilaments = smoothstep(0.48, 0.86, incenseCurl) * smoothstep(0.18, 0.65, _Dissolve01);
                half3 armorBase = _CoreSmokeColor.rgb * (0.54 + 0.80 * vapor) * bronzePatina + _RimSoftColor.rgb * (keySpec * 0.36);
                half3 heroRim   = _RimSoftColor.rgb * rimSoft + _RimTightColor.rgb * (rimTight * 0.84);
                half3 windWisp  = lerp(_BurnOuterColor.rgb, _BurnCoreColor.rgb, saturate(streak * 0.65 + curlFilaments * 0.55)) * ((wispFront + curlFilaments * 0.42) * 0.92);

                half3 col = armorBase + heroRim + windWisp;
                half baseA = lerp(0.12, 0.28, vapor) * bronzePatina * (1.0 - _Dissolve01 * 0.65);
                half rimA  = saturate(rimSoft * 0.50 + rimTight * 0.84 + keySpec * 0.24 + wispFront * 0.54 + curlFilaments * 0.36);
                half alpha = saturate(max(baseA, rimA) * evapMask * globalFade * _Opacity);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
