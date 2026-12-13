Shader "Zaomeng/NineHeaven/Snow Rail"
{
    Properties
    {
        _MainTex("Stone albedo", 2D) = "white" {}
        _BumpMap("Stone normal", 2D) = "bump" {}
        _MetallicGlossMap("Stone metallic and smoothness", 2D) = "black" {}
        _OcclusionMap("Stone AO", 2D) = "white" {}
        _SnowTex("Snow albedo", 2D) = "white" {}
        _SnowNormal("Snow normal", 2D) = "bump" {}
        _SnowTint("Snow tint", Color) = (.84,.90,1,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 280
        CGPROGRAM
        #pragma target 3.0
        #pragma surface surf Standard fullforwardshadows addshadow
        #pragma multi_compile_instancing
        sampler2D _MainTex, _BumpMap, _MetallicGlossMap, _OcclusionMap, _SnowTex, _SnowNormal;
        fixed4 _SnowTint;
        struct Input
        {
            float2 uv_MainTex;
            float3 worldPos;
            float3 worldNormal;
            INTERNAL_DATA
        };

        void surf(Input i, inout SurfaceOutputStandard o)
        {
            half3 outward = normalize(WorldNormalVector(i,half3(0,0,1)));
            float2 snowUV = i.worldPos.xz * 1.14;
            fixed3 snow = tex2D(_SnowTex,snowUV).rgb;
            half breakup = tex2D(_SnowTex,snowUV*.42).r - .55h;
            half cover = smoothstep(.64h,.91h,outward.y + breakup*.42h);
            half4 stone = tex2D(_MainTex,i.uv_MainTex);
            half4 metal = tex2D(_MetallicGlossMap,i.uv_MainTex);
            o.Albedo = lerp(stone.rgb,saturate(snow*1.22h)*_SnowTint.rgb,cover*.98h);
            o.Normal = normalize(lerp(UnpackNormal(tex2D(_BumpMap,i.uv_MainTex)),
                UnpackNormal(tex2D(_SnowNormal,i.uv_MainTex)),cover));
            o.Emission = snow * cover * .025h;
            o.Metallic = metal.r*(1-cover);
            o.Smoothness = lerp(metal.a*.34h,.08h,cover);
            o.Occlusion = lerp(lerp(1,tex2D(_OcclusionMap,i.uv_MainTex).g,.28h),.98h,cover);
        }
        ENDCG
    }
    FallBack "Standard"
}
