Shader "Zaomeng/RealmSkyBlend"
{
    Properties
    {
        _TexA ("Realm A", 2D) = "white" {}
        _TexB ("Realm B", 2D) = "white" {}
        _Blend ("Blend", Range(0,1)) = 0
        _Exposure ("Exposure", Float) = 1
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off
        ZWrite Off
        Fog { Mode Off }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _TexA;
            sampler2D _TexB;
            float _Blend;
            float _Exposure;

            struct appdata { float4 vertex : POSITION; float3 texcoord : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.texcoord;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                // 球面方向 → 经纬 UV（横向 360°、纵向 180°）
                float3 d = normalize(i.dir);
                float2 uv = float2(atan2(d.z, d.x) / 6.2831853 + 0.5, asin(d.y) / 3.14159265 + 0.5);
                fixed4 a = tex2D(_TexA, uv);
                fixed4 b = tex2D(_TexB, uv);
                fixed4 c = lerp(a, b, _Blend);
                return fixed4(c.rgb * _Exposure, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
