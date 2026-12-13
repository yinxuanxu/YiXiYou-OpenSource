Shader "Zaomeng/NineHeaven/WaterfallCascade"
{
    Properties
    {
        _FoamColor ("Bright Water Foam Color", Color) = (0.94, 0.97, 1.00, 1)
        _WaterColor ("Mist Cascade Tint", Color) = (0.72, 0.80, 0.88, 1)
        _Speed ("Flow Speed", Range(0.2, 4.0)) = 1.45
        _Opacity ("Overall Opacity", Range(0, 1.2)) = 0.88
    }

    SubShader
    {
        Tags { "Queue"="Transparent+2" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off
        ZTest LEqual

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            fixed4 _FoamColor;
            fixed4 _WaterColor;
            float _Speed;
            float _Opacity;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_FOG_COORDS(1)
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.5);
                return frac(p.x * p.y);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1, 0));
                float c = Hash21(i + float2(0, 1));
                float d = Hash21(i + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float t = _Time.y * _Speed;
                // Multi-octave silky vertical water ribbons + fine sunlit spray threads
                float2 uv1 = float2(i.uv.x * 14.0, i.uv.y * 4.2 + t);
                float2 uv2 = float2(i.uv.x * 32.0 + 3.7, i.uv.y * 9.5 + t * 1.65);
                float2 uv3 = float2(i.uv.x * 68.0 + 11.2, i.uv.y * 16.0 + t * 2.35);
                float n1 = Noise(uv1);
                float n2 = Noise(uv2);
                float n3 = Noise(uv3);
                float streak = saturate(n1 * 0.45 + n2 * 0.35 + n3 * 0.32);

                // Soft feathered edges horizontally & top crest / turbulent bottom mist plume
                float edgeX = smoothstep(0.0, 0.20, i.uv.x) * smoothstep(1.0, 0.80, i.uv.x);
                float topFade = smoothstep(1.0, 0.90, i.uv.y);
                float botMist = smoothstep(0.0, 0.24, i.uv.y);
                float splashGlow = smoothstep(0.32, 0.08, i.uv.y) * smoothstep(0.0, 0.14, i.uv.y) * 0.35;
                float foam = smoothstep(0.24, 0.78, streak + splashGlow);

                // Subtle HDR sunlit foam highlights so waterfall sparkles brightly against granite cliffs
                float3 col = lerp(_WaterColor.rgb, _FoamColor.rgb * 1.14, foam * 0.88 + 0.12);
                float alpha = saturate((0.32 + 0.72 * streak + splashGlow) * edgeX * topFade * botMist * _Opacity);
                fixed4 outCol = fixed4(col, alpha);
                UNITY_APPLY_FOG(i.fogCoord, outCol);
                return outCol;
            }
            ENDCG
        }
    }
}
