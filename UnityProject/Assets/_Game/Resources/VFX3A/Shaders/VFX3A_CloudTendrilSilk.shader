Shader "Custom/VFX3A/CloudTendrilSilk"
{
    Properties
    {
        [HDR] _CoreColor ("Incandescent Calligraphic White-Gold Filament", Color) = (2.80, 2.05, 0.88, 1.0)
        [HDR] _VeilColor ("Evaporating Golden Mist Veil", Color) = (1.10, 0.74, 0.30, 1.0)
        _FlowSpeed ("Vapor Stream Speed", Float) = 1.95
        _Opacity ("Master Silk Opacity", Range(0.0, 1.5)) = 0.62
        _SoftDepth ("Soft Scene Depth Fade (m)", Range(0.05, 2.0)) = 0.38
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent+13"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Blend SrcAlpha One
        Cull Off
        ZWrite Off
        ZTest LEqual

        Pass
        {
            Name "CloudTendrilSilkCalligraphicV6"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor;
                half4 _VeilColor;
                float _FlowSpeed;
                float _Opacity;
                float _SoftDepth;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float4 screenPos  : TEXCOORD1;
                float  viewDepth  : TEXCOORD2;
                half4  color      : COLOR;
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise2D(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(Hash21(i), Hash21(i + float2(1, 0)), u.x),
                    lerp(Hash21(i + float2(0, 1)), Hash21(i + float2(1, 1)), u.x),
                    u.y);
            }

            float CurlFbm(float2 p)
            {
                float v = 0.54 * Noise2D(p);
                v += 0.28 * Noise2D(p * 2.17 + float2(3.7, 7.1));
                v += 0.18 * Noise2D(p * 4.31 + float2(8.9, 2.3));
                return v;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 pos = IN.positionOS.xyz;
                // Organic curl-drifting flutter tapering cleanly to zero at both ribbon ends
                float u01 = saturate(IN.uv.x);
                float endPin = smoothstep(0.0, 0.22, u01) * (1.0 - smoothstep(0.76, 1.0, u01));
                float t = _Time.y * _FlowSpeed;
                pos.y += (Noise2D(float2(IN.uv.x * 2.4 - t * 0.8, 1.3)) - 0.5) * 0.11 * endPin;
                pos.x += (Noise2D(float2(IN.uv.x * 2.1 - t * 0.7, 7.9)) - 0.5) * 0.12 * endPin;

                VertexPositionInputs vPos = GetVertexPositionInputs(pos);
                OUT.positionCS = vPos.positionCS;
                OUT.uv = IN.uv;
                OUT.screenPos = ComputeScreenPos(vPos.positionCS);
                OUT.viewDepth = -TransformWorldToView(vPos.positionWS).z;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float u01 = saturate(IN.uv.x);
                // Multi-octave curl-noise UV distortion so silk ribbons dissolve organically into cloud vapor!
                float scrollU = IN.uv.x * 2.8 - _Time.y * _FlowSpeed;
                float curlWarpX = (CurlFbm(float2(scrollU * 1.35, IN.uv.y * 2.6)) - 0.5) * 0.45;
                float curlWarpY = (CurlFbm(float2(scrollU * 1.35 + 4.3, IN.uv.y * 2.6 + 9.1)) - 0.5) * 0.34;
                float vWarped = saturate(IN.uv.y + curlWarpY * (0.45 + 0.55 * u01));

                // Razor-thin calligraphic core filament + feathered evaporating vapor shroud (ZERO uniform tube width!)
                float across = sin(vWarped * 3.14159265);
                float coreFilament = pow(saturate(across), 14.0);
                float veilFeather = pow(saturate(across), 3.0);

                float vaporFbm = CurlFbm(float2(scrollU * 2.6 + curlWarpX, vWarped * 4.4));
                float fineStrand = Noise2D(float2(scrollU * 6.5, vWarped * 9.2 + curlWarpX * 2.2));
                // Tail evaporates progressively into broken fine vapor threads
                float tailErode = smoothstep(lerp(0.18, 0.58, u01), 0.92, vaporFbm * 0.65 + fineStrand * 0.35);

                // Strictly ascending double-ended taper (both ends cleanly dissolve to 0 width & 0 alpha!)
                float headFade = smoothstep(0.0, 0.24, u01);
                float tailFade = 1.0 - smoothstep(0.42, 1.0, u01);
                float lengthTaper = headFade * tailFade;

                float2 screenUV = IN.screenPos.xy / max(IN.screenPos.w, 1e-4);
                float sceneRawDepth = SampleSceneDepth(screenUV);
                float sceneEyeDepth = LinearEyeDepth(sceneRawDepth, _ZBufferParams);
                float depthFade = saturate((sceneEyeDepth - IN.viewDepth) / max(_SoftDepth, 0.05));

                half3 col = lerp(_VeilColor.rgb, _CoreColor.rgb, saturate(coreFilament * 1.45));
                half alpha = saturate((veilFeather * tailErode * 0.42 + coreFilament * (0.35 + 0.65 * tailErode) * 0.78)
                                    * lengthTaper * IN.color.a * _Opacity * depthFade);
                return half4(col * IN.color.rgb, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
