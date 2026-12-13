Shader "Zaomeng/Underworld/BossWingGauze_URP"
{
    Properties
    {
        _BaseMap ("Gauze Weave RGBA", 2D) = "white" {}
        _GauzeColor ("Dark Woven Horsehair Color", Color) = (0.14, 0.16, 0.15, 1.0)
        _BacklitColor ("Ghost Gate Backlit Transmission", Color) = (0.28, 0.42, 0.40, 1.0)
        _GridFreq ("Micro-Grid Frequency (U,V)", Vector) = (72.0, 16.0, 0, 0)
        _BaseOpacity ("Base Mesh Opacity", Range(0.10, 0.85)) = 0.42
        _ThreadOpacity ("Thread Opacity Boost", Range(0.05, 0.65)) = 0.34
        _BacklitStrength ("Subtle Backlit Transmission", Range(0.0, 1.5)) = 0.58
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+5"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "WingGauzeForward"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _GauzeColor;
                half4 _BacklitColor;
                float4 _GridFreq;
                float _BaseOpacity;
                float _ThreadOpacity;
                float _BacklitStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 posWS      : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs vp = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = vp.positionCS;
                OUT.posWS      = vp.positionWS;
                OUT.normalWS   = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv         = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 uv = IN.uv;
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv);

                // Crisp woven Tang horsehair silk micro-grid (warp + weft threads catching subtle Ghost Gate backlight!)
                float wx = pow(abs(sin(uv.x * _GridFreq.x * PI)), 0.65);
                float wy = pow(abs(sin(uv.y * _GridFreq.y * PI)), 0.65);
                float weave = saturate(max(wx, wy) * 0.82 + wx * wy * 0.35);

                // Subtle darkened perimeter shadow where silk stretches into the pitted bronze wing frame
                float edgeV = smoothstep(0.0, 0.14, uv.y) * smoothstep(0.0, 0.14, 1.0 - uv.y);
                float edgeU = smoothstep(0.0, 0.08, uv.x) * smoothstep(0.0, 0.10, 1.0 - uv.x);
                float frameAO = 0.52 + 0.48 * edgeU * edgeV;

                float3 V = normalize(GetWorldSpaceViewDir(IN.posWS));
                float3 N = normalize(IN.normalWS);
                float fresnel = pow(1.0 - abs(dot(N, V)), 2.2);

                // Sample ambient/light subtly + gentle Ghost Gate backlit transmission so gauze NEVER vanishes black and NEVER turns opaque beige!
                half3 sh = SampleSH(N);
                half3 baseCol = _GauzeColor.rgb * (0.45 + 0.85 * weave) * (0.55 + tex.rgb * 1.4) + sh * 0.18;
                half3 transCol = _BacklitColor.rgb * _BacklitStrength * (0.35 + 0.65 * weave) * (0.42 + 0.58 * frameAO + 0.35 * fresnel);

                half3 finalCol = (baseCol + transCol) * frameAO;
                half alpha = saturate((_BaseOpacity + weave * _ThreadOpacity + fresnel * 0.14) * lerp(0.85, 1.0, tex.a));
                return half4(finalCol, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
