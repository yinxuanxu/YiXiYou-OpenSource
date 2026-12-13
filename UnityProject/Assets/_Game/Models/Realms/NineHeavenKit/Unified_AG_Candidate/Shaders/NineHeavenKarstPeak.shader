Shader "Zaomeng/NineHeaven/Karst Peak Silhouette"
{
    Properties
    {
        _CliffColor ("Cliff Base Color", Color) = (0.28, 0.31, 0.35, 1)
        _CapColor ("Upper Cap Color", Color) = (0.34, 0.42, 0.33, 1)
        _MistColor ("Base Mist Color", Color) = (0.76, 0.81, 0.86, 1)
        _MistBaseY ("Mist Base World Y", Float) = -20.0
        _MistHeight ("Mist Fade Height", Float) = 65.0
        _SunDir ("Sun Direction", Vector) = (-0.42, 0.36, 0.83, 0)
        _SunColor ("Sun Rim Color", Color) = (1.0, 0.92, 0.78, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            float4 _CliffColor, _CapColor, _MistColor, _SunDir, _SunColor;
            float _MistBaseY, _MistHeight;

            struct AppData { float4 vertex : POSITION; float3 normal : NORMAL; };
            struct V2F
            {
                float4 pos : SV_POSITION;
                float3 worldPos : TEXCOORD0;
                float3 worldNormal : TEXCOORD1;
                UNITY_FOG_COORDS(2)
            };

            V2F Vert(AppData v)
            {
                V2F o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(Hash(i), Hash(i + float2(1, 0)), f.x),
                    lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x),
                    f.y);
            }

            fixed4 Frag(V2F i) : SV_Target
            {
                float3 n = normalize(i.worldNormal);
                float3 sunDir = normalize(_SunDir.xyz);

                // Vertical cliff strata + slope cap (moss / snow / ash depending on tier)
                float strata = Noise(float2(i.worldPos.x * 0.05 + i.worldPos.z * 0.05, i.worldPos.y * 0.14)) * 0.65
                             + Noise(float2(i.worldPos.x * 0.18, i.worldPos.y * 0.35)) * 0.35;
                float capMask = smoothstep(0.42, 0.78, n.y + (strata - 0.5) * 0.25);

                float3 albedo = lerp(_CliffColor.rgb * (0.76 + strata * 0.44), _CapColor.rgb * (0.82 + strata * 0.32), capMask);

                float ndl = saturate(dot(n, sunDir));
                float wrap = saturate((dot(n, sunDir) + 0.35) / 1.35);
                float3 lit = albedo * (0.48 + wrap * 0.55) + _SunColor.rgb * pow(ndl, 3.0) * 0.18;

                // Blend base of mountain seamlessly into cloud sea mist
                float mistT = 1.0 - smoothstep(_MistBaseY, _MistBaseY + _MistHeight, i.worldPos.y);
                lit = lerp(lit, _MistColor.rgb, mistT * 0.88);

                fixed4 col = fixed4(lit, 1.0);
                UNITY_APPLY_FOG(i.fogCoord, col);
                return col;
            }
            ENDCG
        }
    }
}
