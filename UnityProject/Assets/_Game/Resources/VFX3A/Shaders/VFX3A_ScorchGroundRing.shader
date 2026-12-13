Shader "Custom/VFX3A/ScorchGroundRing"
{
    Properties
    {
        _MainTex ("Scorch Ring Decal RGBA", 2D) = "black" {}
        _NoiseTex ("Flow Noise Tile", 2D) = "gray" {}
        _SootColor ("Charred Soot Color", Color) = (0.04, 0.032, 0.028, 1.0)
        [HDR] _EmberColor ("Molten Ember HDR", Color) = (4.2, 1.45, 0.22, 1.0)
        [HDR] _HotCoreColor ("White-Hot Core HDR", Color) = (6.5, 4.1, 1.65, 1.0)
        _SootStrength ("Soot Opacity", Range(0.0, 1.0)) = 0.88
        _EmberGain ("Ember Brightness", Range(0.0, 3.0)) = 1.25
        _Fade ("Global Fade", Range(0.0, 1.0)) = 1.0
        _Reveal ("Radial Draw Reveal", Range(0.0, 1.0)) = 1.0
    }

    SubShader
    {
        Tags { "Queue"="Transparent-10" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off
        Offset -2, -2

        Pass
        {
            Name "ScorchRingPass"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 worldPos   : TEXCOORD1;
            };

            TEXTURE2D(_MainTex);  SAMPLER(sampler_MainTex);
            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _SootColor;
                half4 _EmberColor;
                half4 _HotCoreColor;
                float _SootStrength;
                float _EmberGain;
                float _Fade;
                float _Reveal;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs pos = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = pos.positionCS;
                OUT.uv = IN.uv;
                OUT.worldPos = pos.positionWS;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv);

                // Radial reveal wipe for drawing the fire ring smoothly
                float2 centered = IN.uv - 0.5;
                float ang = (atan2(centered.y, centered.x) + PI) / (2.0 * PI);
                float revealMask = smoothstep(ang - 0.06, ang + 0.02, _Reveal * 1.08);

                // Subtle ember breathing via seamless noise
                float2 nUV1 = IN.uv * 2.6 + float2(_Time.y * 0.09, -_Time.y * 0.06);
                float2 nUV2 = IN.uv * 4.2 - float2(_Time.y * 0.13, _Time.y * 0.08);
                half n1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, nUV1).r;
                half n2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, nUV2).g;
                half flicker = 0.72 + 0.56 * saturate(n1 * 0.65 + n2 * 0.35);

                // Separate dark charcoal soot coverage from glowing molten core
                half lum = max(tex.r, max(tex.g, tex.b));
                half sootAlpha = saturate(tex.a * _SootStrength) * revealMask;
                half emberMask = smoothstep(0.18, 0.62, lum);
                half hotCoreMask = smoothstep(0.68, 0.96, lum);

                half3 emberCol = lerp(_EmberColor.rgb, _HotCoreColor.rgb, hotCoreMask);
                half3 finalCol = lerp(_SootColor.rgb, emberCol * flicker * _EmberGain, emberMask);

                // Slightly brighter alpha where molten core shines so it pops cleanly over overcast stone
                half finalAlpha = saturate(max(sootAlpha, emberMask * 0.95) * revealMask * _Fade);
                return half4(finalCol, finalAlpha);
            }
            ENDHLSL
        }
    }
}
