Shader "Zaomeng/NineHeaven/LivingFoliage"
{
    Properties
    {
        _Color ("Foliage Tint", Color) = (0.94, 0.98, 0.90, 1)
        _MainTex ("Albedo + Alpha Cutout", 2D) = "white" {}
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _Cutoff ("Alpha Cutoff", Range(0.05, 0.85)) = 0.34
        _Smoothness ("Smoothness", Range(0, 0.5)) = 0.14
        _NormalUpBias ("Soft Upward Normal Bias", Range(0, 1)) = 0.68

        [Header(Layered Vertex Color Wind Sway)]
        _WindStrength ("Local Wind Strength", Range(0, 2.0)) = 0.35
        _WindSpeed ("Wind Speed", Range(0.2, 4.0)) = 1.35
        _FlutterAmp ("Needle Tip Flutter", Range(0, 0.15)) = 0.04

        [Header(Translucent Sunlit Scattering)]
        _TranslucencyColor ("Backlight Glow Color", Color) = (0.36, 0.45, 0.28, 1)
        _TranslucencyStrength ("Translucency Strength", Range(0, 0.8)) = 0.36
        _SnowFrost ("Alpine Snow Frost Coverage", Range(0, 1)) = 0.0
    }

    SubShader
    {
        // RenderType=Transparent EXCLUDES thin leaf cards from Built-in _CameraDepthNormalsTexture SSAO -> ZERO black cartoon outlines!
        // Queue=AlphaTest + ZWrite On + alphatest:_Cutoff + addshadow still writes exact depth and casts crisp shadows!
        Tags { "Queue"="AlphaTest" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite On
        LOD 200

        CGPROGRAM
        #pragma surface surf Standard alphatest:_Cutoff vertex:vert fullforwardshadows addshadow
        #pragma target 3.0

        sampler2D _MainTex;
        sampler2D _BumpMap;
        fixed4 _Color;
        half _Smoothness;
        half _NormalUpBias;

        float _WindStrength;
        float _WindSpeed;
        float _FlutterAmp;
        float _NH_WindStrength;

        fixed4 _TranslucencyColor;
        half _TranslucencyStrength;
        half _SnowFrost;

        struct Input
        {
            float2 uv_MainTex;
            float3 viewDir;
            fixed4 color : COLOR;
            fixed facing : VFACE;
        };

        void vert(inout appdata_full v)
        {
            float globalMult = (_NH_WindStrength > 0.001) ? _NH_WindStrength : 1.0;
            float wStr = _WindStrength * globalMult;
            float3 wPos = mul(unity_ObjectToWorld, v.vertex).xyz;

            float t = _Time.y * _WindSpeed;
            float phase = wPos.x * 0.27 + wPos.z * 0.31 + wPos.y * 0.14;

            float trunkSway = sin(t * 0.75 + phase * 0.35) * 0.14 * v.color.r * wStr;
            float branchSway = sin(t * 1.65 + phase * 0.90) * 0.08 * v.color.g * wStr;
            float flutter = sin(t * 4.2 + wPos.x * 3.1 + wPos.z * 2.7) * _FlutterAmp * v.color.b * wStr;

            v.vertex.x += trunkSway + branchSway + flutter;
            v.vertex.z += (trunkSway * 0.65 - branchSway * 0.5) + flutter * 0.8;
            v.vertex.y += abs(flutter) * 0.30;

            // Gently bias vertex normal upward for lush soft foliage shading (no harsh polygonal card facets!)
            v.normal = normalize(lerp(v.normal, float3(0, 1, 0), _NormalUpBias));
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            // Subtle sunlit edge brightening near alpha border to completely eliminate dark cutout fringes
            float edgeSoft = saturate((c.a - 0.34) * 2.8);
            float3 finalAlb = c.rgb * lerp(1.12, 1.0, edgeSoft);
            if (_SnowFrost > 0.001)
            {
                float frostMask = saturate(_SnowFrost * lerp(0.55, 1.15, IN.uv_MainTex.y));
                finalAlb = lerp(finalAlb, float3(0.88, 0.92, 0.97), frostMask);
            }
            o.Albedo = finalAlb;

            // Flip normal on backfaces (VFACE) so Cull Off foliage undersides NEVER render black!
            half3 nrm = UnpackNormal(tex2D(_BumpMap, IN.uv_MainTex));
            nrm = normalize(lerp(nrm, half3(0, 0, 1), 0.55));
            if (IN.facing < 0) nrm.z = -nrm.z;
            o.Normal = nrm;

            o.Metallic = 0.0;
            o.Smoothness = _Smoothness;

            // Soft backlit translucent scatter so foliage glows organically against misty sky
            float rim = pow(1.0 - saturate(abs(dot(nrm, normalize(IN.viewDir)))), 1.6);
            o.Emission = _TranslucencyColor.rgb * _TranslucencyStrength * (0.45 + 0.55 * rim);
            o.Alpha = c.a;
        }
        ENDCG
    }
    FallBack "Transparent/Cutout/Diffuse"
}
