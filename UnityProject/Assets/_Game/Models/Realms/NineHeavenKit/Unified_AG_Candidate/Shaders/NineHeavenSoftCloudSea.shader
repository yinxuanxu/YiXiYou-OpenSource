Shader "Zaomeng/NineHeaven/Soft Cloud Sea"
{
    Properties
    {
        _CrestColor ("Cloud Crest Color", Color) = (0.96, 0.96, 0.95, 1)
        _ShadowColor ("Cloud Trough Color", Color) = (0.58, 0.66, 0.75, 1)
        _Scale ("Noise Scale", Range(0.005, 0.08)) = 0.022
        _Speed ("Drift Speed", Range(0.0, 0.08)) = 0.015
        _Density ("Cloud Density", Range(0.2, 1.2)) = 0.78
        _NearFade ("Camera Near Fade", Range(5, 60)) = 18
        _FarFade ("Camera Far Fade", Range(150, 1200)) = 720
        _Opacity ("Overall Opacity", Range(0.1, 1.0)) = 0.82
    }
    SubShader
    {
        Tags { "Queue"="Transparent-15" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            float4 _CrestColor, _ShadowColor;
            float _Scale, _Speed, _Density, _NearFade, _FarFade, _Opacity;

            struct AppData { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct V2F
            {
                float4 pos : SV_POSITION;
                float3 worldPos : TEXCOORD0;
                float2 uv : TEXCOORD1;
                UNITY_FOG_COORDS(2)
            };

            V2F Vert(AppData v)
            {
                V2F o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.uv = v.uv;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(53.11, 97.43))) * 14375.75); }
            float Noise(float2 p)
            {
                float2 q = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(Hash(q), Hash(q + float2(1, 0)), f.x),
                    lerp(Hash(q + float2(0, 1)), Hash(q + float2(1, 1)), f.x),
                    f.y);
            }
            float Fbm(float2 p)
            {
                float n = 0.0, a = 0.54;
                [unroll]
                for (int j = 0; j < 5; j++)
                {
                    n += a * Noise(p);
                    p = p * 2.04 + float2(7.1, 3.3);
                    a *= 0.48;
                }
                return n;
            }

            fixed4 Frag(V2F i) : SV_Target
            {
                float2 p = i.worldPos.xz * _Scale + float2(_Time.y * _Speed, i.worldPos.y * 0.17);
                float n = Fbm(p);
                float billow = Fbm(p * 1.9 - float2(_Time.y * _Speed * 0.55, 4.2));
                float combined = n * 0.68 + billow * 0.32;
                float rim = Fbm(p + float2(-0.14, 0.11)) - n;

                // Soft mesh edge fade so cloud decks never show rectangular edges
                float2 edge = abs(i.uv - 0.5) * 2.0;
                float edgeFade = 1.0 - smoothstep(0.68, 1.0, max(edge.x, edge.y));

                float dist = length(i.worldPos - _WorldSpaceCameraPos);
                float camFade = smoothstep(_NearFade, _NearFade * 2.4, dist) * (1.0 - smoothstep(_FarFade * 0.65, _FarFade, dist));

                float alpha = smoothstep(0.28, 0.70, combined * _Density) * edgeFade * camFade * _Opacity;
                float3 col = lerp(_ShadowColor.rgb, _CrestColor.rgb, saturate(combined * 1.15 + rim * 2.8));
                fixed4 finalCol = fixed4(col, alpha);
                UNITY_APPLY_FOG(i.fogCoord, finalCol);
                return finalCol;
            }
            ENDCG
        }
    }
}
