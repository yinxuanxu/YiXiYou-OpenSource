Shader "Zaomeng/NineHeaven/BeaconFlame_URP"
{
    Properties
    {
        [HDR] _CoreColor ("Flame Core Color", Color) = (3.4, 1.55, 0.32, 1)
        [HDR] _OuterColor ("Flame Outer Color", Color) = (1.6, 0.32, 0.05, 1)
        _SmokeColor ("Volcanic / Incense Smoke Color", Color) = (0.16, 0.14, 0.15, 1)
        _SmokeMode ("Mode (0 Fire, 1 Smoke)", Range(0, 1)) = 0.0
        _Speed ("Flow Speed", Range(0.2, 4.0)) = 1.45
        _Opacity ("Opacity", Range(0.05, 1.2)) = 0.92
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+20" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _CoreColor;
                float4 _OuterColor;
                float4 _SmokeColor;
                half _SmokeMode;
                float _Speed;
                half _Opacity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float fogCoord : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                float3 normalWS : TEXCOORD3;
            };

            float Hash(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.2);
                return frac(p.x * p.y);
            }
            float Noise(float2 p)
            {
                float2 i = floor(p); float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1,0)), f.x), lerp(Hash(i + float2(0,1)), Hash(i + float2(1,1)), f.x), f.y);
            }
            float Fbm(float2 p)
            {
                return 0.55 * Noise(p) + 0.30 * Noise(p * 2.13 + 7.1) + 0.15 * Noise(p * 4.37 + 19.3);
            }

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posIn = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = posIn.positionCS;
                OUT.positionWS = posIn.positionWS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = IN.uv;
                OUT.fogCoord = ComputeFogFactor(posIn.positionCS.z);
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float2 uv = IN.uv;
                float t = _Time.y * _Speed;
                float3 viewWS = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                // Smoothly fade edge-on crossed quads so ZERO vertical intersection seam ever appears!
                float angleFade = smoothstep(0.18, 0.62, abs(dot(normalize(IN.normalWS), viewWS)));

                if (_SmokeMode > 0.5)
                {
                    float sway = sin(uv.y * 3.8 - t * 0.9) * 0.15 * uv.y + uv.y * 0.22;
                    float n1 = Fbm(float2((uv.x - sway) * 2.8, uv.y * 2.2 - t * 0.45));
                    float n2 = Fbm(float2((uv.x + sway * 0.5) * 5.6 + 3.1, uv.y * 4.4 - t * 0.80));
                    float cloud = saturate(n1 * 0.62 + n2 * 0.38);
                    float radial = 1.0 - smoothstep(0.10, 0.96, abs((uv.x - sway * 0.55) - 0.5) * 2.0 / lerp(0.58, 1.24, uv.y));
                    float vertFade = smoothstep(0.0, 0.16, uv.y) * (1.0 - smoothstep(0.56, 1.0, uv.y));
                    float alpha = saturate(smoothstep(0.20, 0.78, cloud) * radial * vertFade * 1.75 * _Opacity * lerp(0.40, 1.0, angleFade));
                    // Lower volcanic smoke catches rich burnt-ember underglow from the firebed, transitioning into heavy dark charcoal ash aloft!
                    float underglow = pow(saturate(1.0 - uv.y * 1.65), 1.8) * (0.45 + 0.55 * n2);
                    float3 ashCol = lerp(_SmokeColor.rgb * 0.58, _SmokeColor.rgb * 1.18, cloud);
                    float3 col = ashCol + _OuterColor.rgb * (underglow * 0.55);
                    col = MixFog(col, IN.fogCoord);
                    return half4(col, alpha);
                }
                else
                {
                    // Roaring wide multi-tongue beacon flames (turbulent licking tips, zero vertical center crease!)
                    float warp = (Fbm(float2(uv.x * 3.6 + 1.3, uv.y * 3.2 - t * 1.9)) - 0.5) * 0.38;
                    float xShift = abs((uv.x + warp * pow(uv.y, 0.65)) - 0.5) * 2.0;
                    float taper = lerp(0.92, 0.24, pow(uv.y, 0.82));
                    float tongues = Fbm(float2(uv.x * 6.5, uv.y * 4.8 - t * 2.4));
                    float shape = (1.0 - smoothstep(0.05, taper, xShift))
                                * smoothstep(0.0, 0.10, uv.y)
                                * (1.0 - smoothstep(0.32, 0.96, uv.y + (tongues - 0.5) * 0.48));
                    float core = smoothstep(0.34, 0.82, shape * (1.0 - uv.y * 0.50));
                    float3 col = lerp(_OuterColor.rgb, _CoreColor.rgb, core);
                    float alpha = saturate(shape * 1.65 * _Opacity * angleFade);
                    col = MixFog(col, IN.fogCoord);
                    return half4(col, alpha);
                }
            }
            ENDHLSL
        }
    }
    FallBack Off
}
