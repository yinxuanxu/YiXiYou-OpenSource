Shader "Custom/VFX3A/CalligraphySeal"
{
    Properties
    {
        _MainTex ("Calligraphy Ding RGBA", 2D) = "black" {}
        _NoiseTex ("Flow Noise Tile", 2D) = "gray" {}
        [HDR] _GoldColor ("Molten Gold Filaments", Color) = (3.4, 2.05, 0.55, 1.0)
        [HDR] _CoreColor ("Incandescent Brush Core", Color) = (5.2, 3.8, 1.75, 1.0)
        _FlowDistort ("Heat Filament Flow", Range(0.0, 0.06)) = 0.012
        _Translucency ("Armor See-Through Alpha", Range(0.25, 1.0)) = 0.78
        _Dissolve ("Ember Dissolve", Range(0.0, 1.0)) = 0.0
        _Fade ("Global Fade", Range(0.0, 1.0)) = 1.0
    }

    SubShader
    {
        Tags { "Queue"="Transparent+15" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            Name "CalligraphySealPass"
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
            };

            TEXTURE2D(_MainTex);  SAMPLER(sampler_MainTex);
            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _GoldColor;
                half4 _CoreColor;
                float _FlowDistort;
                float _Translucency;
                float _Dissolve;
                float _Fade;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // Subtle rising heat-filament distortion so brushwork feels alive and volumetric
                float2 flowUV = IN.uv * 2.4 + float2(0.0, -_Time.y * 0.22);
                half4 noise = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, flowUV);
                float2 curl = (noise.ba * 2.0 - 1.0) * _FlowDistort;

                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv + curl);
                half lum = max(tex.r, max(tex.g, tex.b));

                // Dissolve smoothly via organic FBM noise on cast-in and release
                half dissolveNoise = noise.r * 0.72 + noise.g * 0.28;
                half cut = smoothstep(_Dissolve - 0.08, _Dissolve + 0.08, dissolveNoise);
                half edgeBurn = smoothstep(_Dissolve - 0.02, _Dissolve + 0.09, dissolveNoise) * (1.0 - smoothstep(_Dissolve + 0.07, _Dissolve + 0.18, dissolveNoise));

                // Translucent dry-brush fibers let dark enemy armor show through thin strokes
                half coreMask = smoothstep(0.62, 0.96, lum);
                half shimmer = 0.88 + 0.18 * sin(_Time.y * 5.2 + IN.uv.y * 9.0 + noise.r * 4.0);
                half3 col = lerp(tex.rgb * _GoldColor.rgb, _CoreColor.rgb, coreMask) * shimmer;
                col += _CoreColor.rgb * edgeBurn * 1.4;

                half alpha = saturate(tex.a * _Translucency * cut * _Fade);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
