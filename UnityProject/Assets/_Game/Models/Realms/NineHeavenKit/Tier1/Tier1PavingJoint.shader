Shader "Zaomeng/NineHeaven/Tier1 Paving Joint"
{
    Properties
    {
        _MainTex ("Paving albedo", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _BumpMap ("Paving normal", 2D) = "bump" {}
        _BumpScale ("Normal strength", Float) = 1
        _MetallicGlossMap ("Smoothness map", 2D) = "white" {}
        _GlossMapScale ("Smoothness", Float) = 0.25
        _OcclusionMap ("AO", 2D) = "white" {}
        _OcclusionStrength ("AO strength", Float) = 0.25
        _JointMask ("Wall edge positions", 2D) = "black" {}
        _ScanHeight ("Stone grains", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard
        #pragma target 3.0
        #include "UnityStandardUtils.cginc"
        sampler2D _MainTex, _BumpMap, _MetallicGlossMap, _OcclusionMap, _JointMask, _ScanHeight;
        float4 _Color;
        float _BumpScale, _GlossMapScale, _OcclusionStrength;
        struct Input { float2 uv_MainTex; float3 worldPos; };
        void surf(Input i, inout SurfaceOutputStandard o)
        {
            float z=i.worldPos.z;
            float4 edge=tex2D(_JointMask,float2(saturate(z/12),.5));
            float side=step(0,i.worldPos.x);
            float distance=lerp(edge.r,edge.g,side)*6-abs(i.worldPos.x);
            float grain=tex2D(_ScanHeight,i.worldPos.xz*.72).r;
            float contact=(1-smoothstep(.02,.27+grain*.3,distance))*
                lerp(edge.b,edge.a,side)*step(0,z)*step(z,12);
            o.Albedo=tex2D(_MainTex,i.uv_MainTex).rgb*_Color.rgb*(1-contact*(.21-grain*.07));
            o.Normal=UnpackScaleNormal(tex2D(_BumpMap,i.uv_MainTex),_BumpScale);
            o.Smoothness=tex2D(_MetallicGlossMap,i.uv_MainTex).a*_GlossMapScale*(1-contact*.40);
            o.Occlusion=lerp(1,tex2D(_OcclusionMap,i.uv_MainTex).g,_OcclusionStrength)*(1-contact*.12);
        }
        ENDCG
    }
    FallBack "Diffuse"
}
