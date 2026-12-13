Shader "Zaomeng/NineHeaven/VolumetricCloudWisp"
{
    Properties
    {
        _MainTex ("Cloud Puff RGBA Texture", 2D) = "white" {}
        _CloudColor ("Cloud Lit Color", Color) = (0.98, 0.99, 1.00, 1)
        _ShadowColor ("Cloud Under-Shadow Color", Color) = (0.70, 0.76, 0.84, 1)
        _Opacity ("Overall Opacity", Range(0, 1.2)) = 0.88
        _SoftFade ("Rock Depth Soft Fade (m)", Range(1.0, 35.0)) = 12.0
        _DriftSpeed ("Subtle UV Drift", Vector) = (0.005, 0.002, 0, 0)
    }

    SubShader
    {
        Tags { "Queue"="Transparent+5" "RenderType"="Transparent" "IgnoreProjector"="True" }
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

            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);

            sampler2D _MainTex;
            fixed4 _CloudColor;
            fixed4 _ShadowColor;
            float _Opacity;
            float _SoftFade;
            float4 _DriftSpeed;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                float3 normal : NORMAL;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 projPos : TEXCOORD1;
                float3 worldPos : TEXCOORD2;
                float3 worldNormal : TEXCOORD3;
                fixed4 color : COLOR;
                UNITY_FOG_COORDS(4)
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.projPos = ComputeScreenPos(o.pos);
                COMPUTE_EYEDEPTH(o.projPos.z);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                o.color = v.color;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 tex = tex2D(_MainTex, i.uv);
                float alphaTex = tex.a;

                // Camera-depth soft intersection fade so clouds MELT smoothly around cliff rocks (ZERO hard seam!)
                float sceneZ = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.projPos)));
                float partZ = i.projPos.z;
                float depthFade = saturate((sceneZ - partZ) / max(0.5, _SoftFade));
                float nearFade = saturate((partZ - 3.0) / 9.0);

                // Smoothly fade cloud cards viewed nearly edge-on so ZERO sharp horizontal streak lines ever appear!
                float3 viewDir = normalize(i.worldPos - _WorldSpaceCameraPos);
                float grazeFade = smoothstep(0.06, 0.35, abs(dot(normalize(i.worldNormal), viewDir)));

                float lum = dot(tex.rgb, float3(0.299, 0.587, 0.114));
                float billow = smoothstep(0.26, 0.90, lum);
                float3 col = lerp(_ShadowColor.rgb, _CloudColor.rgb, billow) * lerp(float3(0.94, 0.96, 1.0), tex.rgb / max(lum, 0.15), 0.35);
                float alpha = saturate(alphaTex * _Opacity) * depthFade * nearFade * grazeFade * i.color.a;

                fixed4 outCol = fixed4(col * i.color.rgb, alpha);
                UNITY_APPLY_FOG(i.fogCoord, outCol);
                return outCol;
            }
            ENDCG
        }
    }
}
