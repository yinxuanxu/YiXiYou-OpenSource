Shader "Zaomeng/NineHeaven/VolumetricCloudWisp_URP"
{
    Properties
    {
        _MainTex ("Cloud Puff RGBA Texture", 2D) = "white" {}
        _CloudColor ("Cloud Lit Color", Color) = (0.99, 0.995, 1.00, 1)
        _ShadowColor ("Cloud Under-Shadow Color", Color) = (0.62, 0.69, 0.78, 1)
        _Opacity ("Overall Opacity", Range(0, 1.2)) = 0.92
        _SoftFade ("Rock Depth Soft Fade (m)", Range(1.0, 35.0)) = 14.0
        _DriftSpeed ("Subtle UV Drift", Vector) = (0.005, 0.002, 0, 0)
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent+5"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off
        ZTest LEqual

        Pass
        {
            Name "VolumetricCloudWisp"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _CloudColor;
                float4 _ShadowColor;
                float _Opacity;
                float _SoftFade;
                float4 _DriftSpeed;
            CBUFFER_END

            float  _NH_TOD_Active;
            float4 _NH_TOD_CloudSeaCrest;
            float4 _NH_TOD_CloudSeaShadow;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float3 normalOS : NORMAL;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 screenPos : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                float3 normalWS : TEXCOORD3;
                float4 color : COLOR;
                float fogCoord : TEXCOORD4;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posIn = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = posIn.positionCS;
                OUT.uv = TRANSFORM_TEX(IN.uv, _MainTex);
                OUT.screenPos = ComputeScreenPos(posIn.positionCS);
                OUT.positionWS = posIn.positionWS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.color = IN.color;
                OUT.fogCoord = ComputeFogFactor(posIn.positionCS.z);
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv);

                // TRUE URP CAMERA-DEPTH SOFT INTERSECTION FADE (Zero hard clipping seams against cliffs or piers!)
                float2 screenUV = IN.screenPos.xy / max(IN.screenPos.w, 1e-5);
                float rawDepth = SampleSceneDepth(screenUV);
                float sceneZ = LinearEyeDepth(rawDepth, _ZBufferParams);
                float partZ = LinearEyeDepth(IN.positionCS.z, _ZBufferParams);
                float depthFade = saturate((sceneZ - partZ) / max(0.5, _SoftFade));
                float nearFade = saturate((partZ - 3.0) / 9.0);

                float3 viewDir = normalize(IN.positionWS - _WorldSpaceCameraPos);
                float grazeFade = smoothstep(0.06, 0.35, abs(dot(normalize(IN.normalWS), viewDir)));

                // Crisp sunlit silver-warm cloud tops vs cool alpine slate cloud bellies (automatically shifts across 24h Time-of-Day!)
                Light mainLight = GetMainLight();
                float todW = saturate(_NH_TOD_Active);
                float3 sunChroma = mainLight.color / max(1.0, max(mainLight.color.r, max(mainLight.color.g, mainLight.color.b)));
                float sunFwd = pow(saturate(dot(viewDir, mainLight.direction) * 0.5 + 0.5), 3.0);
                float3 sunRim = lerp(float3(1.06, 1.01, 0.94), sunChroma * 1.15, todW) * (sunFwd * 0.24);

                float lum = dot(tex.rgb, float3(0.299, 0.587, 0.114));
                float billow = smoothstep(0.24, 0.88, lum);
                float3 baseLit = lerp(_CloudColor.rgb, _NH_TOD_CloudSeaCrest.rgb, todW);
                float3 baseShad = lerp(_ShadowColor.rgb, _NH_TOD_CloudSeaShadow.rgb, todW);
                float3 litCloud = baseLit * 1.04 + sunRim * billow;
                float3 col = lerp(baseShad, litCloud, billow)
                           * lerp(float3(0.95, 0.97, 1.0), tex.rgb / max(lum, 0.15), 0.34);
                float alpha = saturate(tex.a * _Opacity) * depthFade * nearFade * grazeFade * IN.color.a;

                half4 outCol = half4(col * IN.color.rgb, alpha);
                outCol.rgb = MixFog(outCol.rgb, InitializeInputDataFog(float4(IN.positionWS, 1.0), IN.fogCoord));
                return outCol;
            }
            ENDHLSL
        }
    }
}
