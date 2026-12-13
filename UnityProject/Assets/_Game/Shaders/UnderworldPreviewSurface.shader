Shader "Zaomeng/Underworld Preview Surface"
{
    Properties
    {
        _Color ("Base tint", Color) = (0.4, 0.43, 0.46, 1)
        _Metallic ("Metallic", Range(0, 1)) = 0
        _Smoothness ("Smoothness", Range(0, 1)) = 0.25
        _Weathering ("Weathering", Range(0, 1)) = 0.52
        _Glow ("Cold glow", Color) = (0, 0, 0, 1)
        _LampGlass ("Frosted lantern pane", Range(0, 1)) = 0
        _GlassPower ("Lantern glow strength", Range(0, 2)) = 0.22
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "DisableBatching"="True" }
        LOD 200
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows vertex:vert
        #pragma target 3.0

        struct Input { float3 worldPos; float3 localPosition; };
        fixed4 _Color, _Glow;
        half _Metallic, _Smoothness, _Weathering, _LampGlass, _GlassPower;

        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.localPosition = v.vertex.xyz;
        }

        float hashCell(float3 p)
        {
            p = frac(p * 0.3183099 + 0.12) * 17.0;
            return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
        }

        float grain(float3 p)
        {
            float3 cell = floor(p);
            float3 a = frac(p);
            a = a * a * (3.0 - 2.0 * a);
            float x0 = lerp(hashCell(cell), hashCell(cell + float3(1,0,0)), a.x);
            float x1 = lerp(hashCell(cell + float3(0,1,0)), hashCell(cell + float3(1,1,0)), a.x);
            float x2 = lerp(hashCell(cell + float3(0,0,1)), hashCell(cell + float3(1,0,1)), a.x);
            float x3 = lerp(hashCell(cell + float3(0,1,1)), hashCell(cell + float3(1,1,1)), a.x);
            return lerp(lerp(x0, x1, a.y), lerp(x2, x3, a.y), a.z);
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float coarse = grain(IN.worldPos * float3(4, 7, 4));
            float fine = grain(IN.worldPos * 39.0);
            float mottling = coarse * 0.68 + fine * 0.32;
            o.Albedo = _Color.rgb * lerp(1.0, 0.52 + 0.58 * mottling, _Weathering);
            o.Smoothness = _Smoothness * (0.75 + fine * 0.40);
            o.Metallic = _Metallic;
            o.Emission = _Glow.rgb;
            if (_LampGlass > 0.5)
            {
                float windowAcross = min(abs(IN.localPosition.x), abs(IN.localPosition.z));
                float windowY = IN.localPosition.y;
                float2 haloUv = float2(windowAcross / 0.105, (windowY - 0.895) / 0.095);
                float2 wickUv = float2(windowAcross / 0.040, (windowY - 0.863) / 0.061);
                float diffuseHalo = exp2(-dot(haloUv, haloUv) * 1.35);
                float wick = exp2(-dot(wickUv, wickUv) * 1.75);
                float shine = (0.075 + diffuseHalo * 0.44 + wick * 0.43) * _GlassPower;
                o.Albedo *= 0.44;
                o.Emission += shine * half3(0.83, 0.91, 1.0);
            }
            o.Alpha = 1.0;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
