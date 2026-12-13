Shader "Zaomeng/NineHeaven/AmbientParticle_URP"
{
    Properties
    {
        _MainTex ("Painterly Sprite RGBA", 2D) = "white" {}
        _UseTex ("Use Sprite Texture (0 Procedural 1 Sprite)", Float) = 0
        _Color ("Base Tint", Color) = (1, 1, 1, 1)
        _ShapeMode ("Shape (0 SoftOrb 1 Petal 2 Snow 3 Mist 4 Spark 5 RainStreak)", Float) = 0
        _SoftDepthFade ("Depth Intersection Softness", Range(0.05, 4.0)) = 1.0
        _NearCamFade ("Near Camera Lens Fade (m)", Range(0.5, 5.0)) = 2.6
        _HDRBoost ("HDR Emissive Boost", Range(0.5, 4.5)) = 1.25
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+5" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "AmbientParticleURP"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _UseTex;
                float _ShapeMode;
                float _SoftDepthFade;
                float _NearCamFade;
                float _HDRBoost;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 color      : COLOR;
                float2 uv         : TEXCOORD0;
                float4 screenPos  : TEXCOORD1;
                float  fogFactor  : TEXCOORD2;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs vp = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = vp.positionCS;
                OUT.color = IN.color;
                OUT.uv = IN.uv;
                OUT.screenPos = ComputeScreenPos(vp.positionCS);
                OUT.fogFactor = ComputeFogFactor(vp.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 p = IN.uv * 2.0 - 1.0;
                float r = length(p);
                float3 texRgb = float3(1, 1, 1);
                float shapeAlpha = 0.0;
                float coreGlow = 0.0;

                if (_UseTex > 0.5)
                {
                    half4 s = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv);
                    texRgb = s.rgb;
                    shapeAlpha = s.a;
                    coreGlow = smoothstep(0.45, 0.95, s.a) * 0.45;
                }
                else if (_ShapeMode < 0.5) // 0: Soft Wispy Dust Mote / Firefly
                {
                    shapeAlpha = exp(-r * r * 5.2) * smoothstep(1.0, 0.2, r);
                    coreGlow = exp(-r * r * 16.0);
                }
                else if (_ShapeMode < 1.5) // 1: Organic Peach Petal / Leaf
                {
                    float2 q = float2(p.x * 1.45, p.y * 0.92 + p.x * p.x * 0.22);
                    float d = length(q);
                    shapeAlpha = smoothstep(0.95, 0.42, d);
                    coreGlow = smoothstep(0.7, 0.0, d) * 0.20;
                }
                else if (_ShapeMode < 2.5) // 2: Soft Natural Snow Fleck (ZERO star stamp!)
                {
                    shapeAlpha = exp(-r * r * 4.8) * smoothstep(1.0, 0.22, r);
                    coreGlow = exp(-r * r * 10.0) * 0.25;
                }
                else if (_ShapeMode < 3.5) // 3: Soft Volumetric Mist
                {
                    shapeAlpha = pow(saturate(1.0 - r), 2.3);
                }
                else if (_ShapeMode < 4.5) // 4: Glowing Volcanic Ember / Brazier Spark
                {
                    float2 q = float2(p.x * 1.85, p.y * 0.80);
                    float d = length(q);
                    shapeAlpha = exp(-d * d * 5.5) * smoothstep(1.0, 0.15, d);
                    coreGlow = exp(-d * d * 20.0);
                }
                else // 5: Crisp Slanted Storm Rain Streak
                {
                    float2 q = float2(p.x * 5.6, p.y * 0.92);
                    float d = length(q);
                    shapeAlpha = smoothstep(1.0, 0.16, d) * (1.0 - abs(p.y));
                    coreGlow = 0.25;
                }

                float2 screenUV = IN.screenPos.xy / max(IN.screenPos.w, 1e-5);
                float sceneEyeZ = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float partEyeZ = IN.screenPos.w;
                float depthSoft = saturate((sceneEyeZ - partEyeZ) / max(0.08, _SoftDepthFade));
                // Strict camera-lens near fade prevents giant blurry blobs from ever photobombing close to the lens!
                float nearSoft = smoothstep(max(0.6, _NearCamFade * 0.45), max(1.2, _NearCamFade), partEyeZ);

                float4 baseCol = IN.color * _Color;
                float3 rgb = baseCol.rgb * texRgb * lerp(_HDRBoost, _HDRBoost * 1.55, coreGlow);
                float alpha = saturate(baseCol.a * shapeAlpha * depthSoft * nearSoft);
                if (alpha < 0.004) discard;
                rgb = MixFog(rgb, IN.fogFactor);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
