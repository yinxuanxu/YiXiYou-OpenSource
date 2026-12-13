Shader "Zaomeng/NineHeaven/GlacialIce_VNext"
{
    Properties
    {
        _IceColor ("Glacial Core Color", Color) = (0.72, 0.86, 0.96, 1)
        _FrostColor ("Frosted Rim Snow Color", Color) = (0.94, 0.98, 1.00, 1)
        _BumpMap ("Ice Facet Normal", 2D) = "bump" {}
        _BumpScale ("Ice Facet Strength", Range(0, 2.0)) = 0.95
        _Smoothness ("Ice Glossiness", Range(0.5, 1.0)) = 0.94
        _Opacity ("Ice Opacity", Range(0.4, 1.0)) = 0.86
        _FresnelGlow ("Translucent Edge Glow", Range(0, 1.5)) = 0.62
    }

    SubShader
    {
        Tags { "Queue"="Transparent+1" "RenderType"="Transparent" }
        LOD 200
        Cull Off

        CGPROGRAM
        #pragma surface surf Standard alpha:fade fullforwardshadows
        #pragma target 3.0

        sampler2D _BumpMap;
        fixed4 _IceColor;
        fixed4 _FrostColor;
        half _BumpScale;
        half _Smoothness;
        half _Opacity;
        half _FresnelGlow;

        struct Input
        {
            float3 worldPos;
            float3 worldNormal;
            float3 viewDir;
            INTERNAL_DATA
        };

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float2 uv = float2(IN.worldPos.x + IN.worldPos.z, IN.worldPos.y * 0.45) * 0.32;
            half3 nrm = UnpackScaleNormal(tex2D(_BumpMap, uv), _BumpScale);
            o.Normal = nrm;

            float3 wn = WorldNormalVector(IN, nrm);
            float frost = saturate(wn.y * 0.7 + 0.3);
            float ndotv = saturate(dot(normalize(nrm), normalize(IN.viewDir)));
            float fresnel = pow(1.0 - ndotv, 2.4);

            o.Albedo = lerp(_IceColor.rgb, _FrostColor.rgb, saturate(frost * 0.55 + fresnel * 0.55));
            o.Metallic = 0.08;
            o.Smoothness = _Smoothness;
            o.Emission = lerp(_IceColor.rgb, _FrostColor.rgb, fresnel) * (_FresnelGlow * (0.30 + 0.70 * fresnel));
            o.Alpha = saturate(_Opacity + fresnel * 0.14);
        }
        ENDCG
    }
    FallBack "Transparent/Diffuse"
}
