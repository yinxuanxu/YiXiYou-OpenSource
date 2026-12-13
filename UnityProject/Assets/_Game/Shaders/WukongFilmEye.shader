Shader "Zaomeng/WukongFilmEye"
{
    Properties
    {
        _Color ("Eye Tint", Color) = (1.0, 1.0, 1.0, 1.0)
        _MainTex ("Iris & Sclera (RGB)", 2D) = "white" {}
        _AmbientFill ("Base Eye Luminosity", Range(0.4, 1.0)) = 0.78
        _DirectStrength ("Direct Light Contribution", Range(0.0, 0.5)) = 0.24
        _CatchlightStrength ("Pinpoint Catchlight", Range(0.0, 1.5)) = 0.55
        _CatchlightPower ("Catchlight Sharpness", Range(32.0, 256.0)) = 140.0
        [HDR] _EmissionColor ("Skill Glow Emission", Color) = (0.0, 0.0, 0.0, 1.0)
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 200

        CGPROGRAM
        // noambient: ZERO gray-blue skybox cubemap veil -> jet-black pupil, vivid deep chestnut-amber iris, crisp white sclera!
        // Preserves _Color and _EmissionColor so Q (火眼金睛) MaterialPropertyBlock flares blazing red-gold automatically!
        #pragma surface surf FilmEye fullforwardshadows addshadow noambient
        #pragma target 3.0

        sampler2D _MainTex;
        fixed4 _Color;
        half _AmbientFill;
        half _DirectStrength;
        half _CatchlightStrength;
        half _CatchlightPower;
        half4 _EmissionColor;

        struct Input
        {
            float2 uv_MainTex;
            float3 viewDir;
        };

        half4 LightingFilmEye(SurfaceOutput s, half3 lightDir, half3 viewDir, half atten)
        {
            half3 lc = _LightColor0.rgb;
            half lum = dot(lc, half3(0.299h, 0.587h, 0.114h));
            half normLum = lum / (0.50h + lum);

            half ndl = dot(s.Normal, lightDir);
            half wrapNdl = saturate((ndl + 0.50h) / 1.50h) * lerp(1.0h, atten, 0.40h);

            // Crisp pinpoint specular sparkle ONLY (never a broad foggy glare!)
            half3 h = normalize(lightDir + viewDir);
            half spec = pow(saturate(dot(s.Normal, h)), _CatchlightPower) * _CatchlightStrength * saturate(ndl) * normLum;

            half3 col = s.Albedo * (normLum * _DirectStrength * 1.15h * wrapNdl) + half3(1.0h, 0.98h, 0.95h) * spec;
            return half4(col, s.Alpha);
        }

        void surf(Input IN, inout SurfaceOutput o)
        {
            fixed4 tex = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            o.Albedo = tex.rgb;
            // Base clean luminosity + additive Q EyeBeam red-gold emission when cast
            o.Emission = tex.rgb * _AmbientFill + _EmissionColor.rgb;
            o.Alpha = tex.a;
        }
        ENDCG
    }

    FallBack "Standard"
}
