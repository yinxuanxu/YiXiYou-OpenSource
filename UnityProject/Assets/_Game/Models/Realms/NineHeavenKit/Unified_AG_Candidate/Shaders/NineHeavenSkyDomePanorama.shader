Shader "Zaomeng/NineHeaven/PanoramaSky"
{
    Properties
    {
        _SkyTex ("Overcast Upper Sky Panorama", 2D) = "white" {}
        _Tint ("Sky Tint", Color) = (0.97, 0.99, 1.02, 1)
        _HorizonColor ("Lower Horizon Mist Color", Color) = (0.86, 0.90, 0.94, 1)
        _LowerMistColor ("Below Horizon Cloud Mist", Color) = (0.78, 0.83, 0.89, 1)
        _Exposure ("Exposure", Range(0.5, 1.8)) = 1.05
        _Rotation ("Yaw Rotation (deg)", Range(0, 360)) = 25
        _RawPreserve ("Preserve Dramatic Sky Color/Contrast (0 T1-T2 Overcast, 1 Raw)", Range(0, 1)) = 0.0
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _SkyTex;
            fixed4 _Tint;
            fixed4 _HorizonColor;
            fixed4 _LowerMistColor;
            float _Exposure;
            float _Rotation;
            float _RawPreserve;

            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float rad = _Rotation * 0.01745329;
                float cs = cos(rad), sn = sin(rad);
                float3 rd = float3(d.x * cs - d.z * sn, d.y, d.x * sn + d.z * cs);

                float u = atan2(rd.x, rd.z) / (2.0 * 3.14159265) + 0.5;
                // Map elevation [0 .. 58 deg] cleanly across the dramatic cloud panorama so storm clouds & crepuscular rays fill camera view!
                float elev = asin(clamp(rd.y, -1.0, 1.0)) / (0.5 * 3.14159265);
                float v = saturate(elev * 1.55);

                float3 rawSky = tex2D(_SkyTex, float2(u, v)).rgb;
                // Airy luminous celestial overcast mountain sky (lifts overly dark storm navy into T1/T2 pale silver-slate & bright cloud breaks!)
                float lum = dot(rawSky, float3(0.299, 0.587, 0.114));
                float3 graded = lerp(lum.xxx, rawSky, 0.62);
                float3 lifted = lerp(float3(0.42, 0.48, 0.56), float3(1.04, 1.05, 1.06), smoothstep(0.08, 0.90, pow(saturate(graded), 0.85)));
                float3 chosen = lerp(lifted, rawSky, _RawPreserve);
                float3 skyCol = chosen * _Tint.rgb * _Exposure;
                skyCol += saturate((lum - 0.70) * 2.8) * float3(0.18, 0.20, 0.22) * (1.0 - _RawPreserve * 0.65);
                float horizonBlend = smoothstep(-0.02, 0.16, elev);
                float3 lowerCol = lerp(_LowerMistColor.rgb, _HorizonColor.rgb, smoothstep(-0.38, 0.04, elev));
                float3 col = lerp(lowerCol, skyCol, horizonBlend);
                return fixed4(col, 1.0);
            }
            ENDCG
        }
    }
}
