Shader "Zaomeng/WukongFilmSkin"
{
    Properties
    {
        _Color ("Skin Tint", Color) = (1.0, 0.99, 0.98, 1.0)
        _MainTex ("Albedo (RGB)", 2D) = "white" {}
        _AmbientFill ("Soft Ambient Fill", Color) = (0.80, 0.77, 0.76, 1.0)
        _DirectStrength ("Direct Sun Contribution", Range(0.0, 0.8)) = 0.28
        _WrapAmount ("Diffuse Wrap (Softness)", Range(0.0, 1.0)) = 0.55
        _SSSColor ("Subsurface Scatter Color", Color) = (0.96, 0.66, 0.58, 1.0)
        _SSSStrength ("Subsurface Strength", Range(0.0, 0.3)) = 0.06
        _LightNeutralize ("Anti-Yellow Light Neutralize", Range(0.0, 1.0)) = 0.85
        _ShadowStrength ("Shadow Depth", Range(0.0, 1.0)) = 0.42
        _SpecStrength ("Velvet Sheen Strength", Range(0.0, 0.2)) = 0.035
        _SpecPower ("Velvet Sheen Softness", Range(4.0, 64.0)) = 18.0
        _RimColor ("Soft Rim Color", Color) = (1.0, 0.96, 0.93, 1.0)
        _RimStrength ("Rim Strength", Range(0.0, 0.4)) = 0.10
        _RimPower ("Rim Power", Range(1.5, 8.0)) = 3.6
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 200

        CGPROGRAM
        // noambient + controlled [0.78 .. 1.00] luminous skin range: fair, fresh peach even when backlit, never dark and never blown-out!
        #pragma surface surf FilmSkin fullforwardshadows addshadow noambient finalcolor:ApplySoftShoulder
        #pragma target 3.0

        sampler2D _MainTex;
        fixed4 _Color;
        fixed4 _AmbientFill;
        half _DirectStrength;
        half _WrapAmount;
        fixed4 _SSSColor;
        half _SSSStrength;
        half _LightNeutralize;
        half _ShadowStrength;
        half _SpecStrength;
        half _SpecPower;
        fixed4 _RimColor;
        half _RimStrength;
        half _RimPower;

        struct Input
        {
            float2 uv_MainTex;
            float3 viewDir;
        };

        half4 LightingFilmSkin(SurfaceOutput s, half3 lightDir, half3 viewDir, half atten)
        {
            half3 lc = _LightColor0.rgb;
            half lum = dot(lc, half3(0.299h, 0.587h, 0.114h));

            half normLum = lum / (0.50h + lum);
            half3 rawTint = lc / max(lum, 1e-4h);
            half3 cleanTint = lerp(rawTint, half3(1.0h, 0.99h, 0.98h), _LightNeutralize);
            half3 directLight = cleanTint * (normLum * _DirectStrength * 1.20h);

            half ndl = dot(s.Normal, lightDir);
            half shadowAtten = lerp(1.0h, atten, _ShadowStrength);
            half wrapNdl = saturate((ndl + _WrapAmount) / (1.0h + _WrapAmount)) * shadowAtten;

            half sssBand = saturate(1.0h - abs(ndl * shadowAtten - 0.05h) * 2.0h);
            sssBand = sssBand * sssBand * _SSSStrength * normLum;

            half3 halfVec = normalize(lightDir + viewDir);
            half ndh = saturate(dot(s.Normal, halfVec));
            half spec = pow(ndh, _SpecPower) * _SpecStrength * saturate(ndl) * shadowAtten * normLum;

            half ndv = saturate(dot(s.Normal, viewDir));
            half rim = pow(1.0h - ndv, _RimPower) * _RimStrength * normLum * (0.45h + 0.55h * saturate(ndl + 0.5h));

            half3 col = s.Albedo * (directLight * wrapNdl + _SSSColor.rgb * sssBand)
                      + cleanTint * spec
                      + _RimColor.rgb * rim;
            return half4(col, s.Alpha);
        }

        void ApplySoftShoulder(Input IN, SurfaceOutput o, inout fixed4 color)
        {
            #ifndef UNITY_PASS_FORWARDADD
            // Hue-preserving gentle highlight roll-off above 0.88 so sunlit skin stays luminous creamy peach without white/yellow clipping
            half3 c = max(color.rgb, 0.0h);
            half y = dot(c, half3(0.299h, 0.587h, 0.114h));
            if (y > 0.88h)
            {
                half knee = y - 0.88h;
                half newY = 0.88h + knee / (1.0h + knee * 1.6h);
                c *= (newY / max(y, 1e-4h));
            }
            color.rgb = saturate(c);
            #endif
        }

        void surf(Input IN, inout SurfaceOutput o)
        {
            fixed4 tex = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            o.Albedo = tex.rgb;
            o.Emission = tex.rgb * _AmbientFill.rgb;
            o.Alpha = tex.a;
        }
        ENDCG
    }

    FallBack "Standard"
}
