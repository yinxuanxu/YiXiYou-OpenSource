Shader "Zaomeng/NineHeaven/SunShaftCard"
{
    Properties
    {
        _ShaftColor ("Sun Shaft Tint", Color) = (0.94, 0.96, 1.0, 1)
        _Intensity ("Shaft Intensity", Range(0, 0.45)) = 0.14
        _SoftFade ("Depth Soft Fade (m)", Range(1.0, 25.0)) = 8.0
        _RayCount ("Ray Streak Frequency", Range(1.0, 10.0)) = 3.5
    }

    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha One
        Cull Off
        ZWrite Off
        ZTest LEqual

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);

            fixed4 _ShaftColor;
            float _Intensity;
            float _SoftFade;
            float _RayCount;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                float3 normal : NORMAL;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 projPos : TEXCOORD1;
                float3 worldNormal : TEXCOORD2;
                float3 viewDir : TEXCOORD3;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.projPos = ComputeScreenPos(o.pos);
                COMPUTE_EYEDEPTH(o.projPos.z);
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                float3 wPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.viewDir = normalize(_WorldSpaceCameraPos - wPos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // Soft vertical beam falloff (brighter near source top, melts smoothly downward)
                float vFade = smoothstep(0.0, 0.35, i.uv.y) * smoothstep(1.0, 0.72, i.uv.y);
                float hFade = sin(i.uv.x * 3.14159265);
                hFade = pow(saturate(hFade), 1.6);

                // Subtle animated light streaks
                float streak = 0.65 + 0.35 * sin(i.uv.x * _RayCount * 6.28318 + _Time.y * 0.25)
                                           * sin(i.uv.x * (_RayCount * 1.73) * 6.28318 - _Time.y * 0.17);

                // Fade cleanly when viewed edge-on so card never looks like a flat plane
                float facing = pow(abs(dot(normalize(i.worldNormal), normalize(i.viewDir))), 1.4);

                float sceneZ = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.projPos)));
                float depthFade = saturate((sceneZ - i.projPos.z) / max(0.5, _SoftFade));
                float nearFade = saturate((i.projPos.z - 4.0) / 8.0);

                float alpha = vFade * hFade * streak * facing * depthFade * nearFade * _Intensity;
                return fixed4(_ShaftColor.rgb, alpha);
            }
            ENDCG
        }
    }
}
