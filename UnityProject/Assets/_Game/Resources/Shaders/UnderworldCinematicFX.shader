Shader "Hidden/YiXiYou/CinematicGrading"
{
    Properties
    {
        _MainTex ("Screen", 2D) = "white" {}
        _BloomTex ("Bloom", 2D) = "black" {}
        _AOTex ("Half-Res SSAO", 2D) = "white" {}
        _Exposure ("Exposure", Float) = 1.15
        _Contrast ("Contrast", Float) = 1.06
        _BloomIntensity ("Bloom Intensity", Float) = 0.32
        _BloomThreshold ("Bloom Threshold", Float) = 0.85
        _Vignette ("Vignette", Float) = 0.22
        _AOStrength ("SSAO Strength", Float) = 0.65
        _AORadius ("SSAO Radius", Float) = 0.55
        _IsLinear ("Is Linear Color Space", Float) = 0.0
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        // Pass 0: Threshold Prefilter (4-tap box downsample -> zero fireflies)
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment fragPrefilter
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _BloomThreshold, _IsLinear;

            float3 toLin(float3 c) { return _IsLinear < 0.5 ? pow(max(c, 0.0), 2.2) : c; }

            fixed4 fragPrefilter(v2f_img i) : SV_Target
            {
                float2 d = _MainTex_TexelSize.xy;
                float3 c = (toLin(tex2D(_MainTex, i.uv + float2(-d.x, -d.y)).rgb)
                          + toLin(tex2D(_MainTex, i.uv + float2( d.x, -d.y)).rgb)
                          + toLin(tex2D(_MainTex, i.uv + float2(-d.x,  d.y)).rgb)
                          + toLin(tex2D(_MainTex, i.uv + float2( d.x,  d.y)).rgb)) * 0.25;
                float luma = dot(c, float3(0.2126, 0.7152, 0.0722));
                float w = smoothstep(_BloomThreshold, _BloomThreshold + 0.55, luma);
                return fixed4(min(c, 6.0) * w, 1.0);
            }
            ENDCG
        }

        // Pass 1: Smooth Kawase/Tent Blur (zero ghosting!)
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment fragBlur
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _BlurSpread;

            fixed4 fragBlur(v2f_img i) : SV_Target
            {
                float2 d = _MainTex_TexelSize.xy * _BlurSpread;
                float3 c = tex2D(_MainTex, i.uv).rgb * 0.25
                         + (tex2D(_MainTex, i.uv + float2(-d.x, -d.y)).rgb
                          + tex2D(_MainTex, i.uv + float2( d.x, -d.y)).rgb
                          + tex2D(_MainTex, i.uv + float2(-d.x,  d.y)).rgb
                          + tex2D(_MainTex, i.uv + float2( d.x,  d.y)).rgb) * 0.125
                         + (tex2D(_MainTex, i.uv + float2( d.x * 1.5, 0)).rgb
                          + tex2D(_MainTex, i.uv + float2(-d.x * 1.5, 0)).rgb
                          + tex2D(_MainTex, i.uv + float2(0,  d.y * 1.5)).rgb
                          + tex2D(_MainTex, i.uv + float2(0, -d.y * 1.5)).rgb) * 0.0625;
                return fixed4(c, 1.0);
            }
            ENDCG
        }

        // Pass 2: Zero-Extra-Pass Half-Res Depth SSAO (uses free Deferred _CameraDepthTexture, symmetric pairs cancel slope banding)
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment fragSSAO
            #include "UnityCG.cginc"

            sampler2D _CameraDepthTexture;
            float4 _MainTex_TexelSize;
            float _AOStrength, _AORadius;

            fixed4 fragSSAO(v2f_img i) : SV_Target
            {
                if (_AOStrength <= 0.001) return fixed4(1, 1, 1, 1);

                float2 uv = i.uv;
                float rawD = SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, uv);
                float eyeZ = LinearEyeDepth(rawD);
                if (eyeZ >= _ProjectionParams.z * 0.98) return fixed4(1, 1, 1, 1);

                // Screen-space radius proportional to world radius / depth
                float2 radUV = (_AORadius / max(eyeZ, 0.8)) * float2(_MainTex_TexelSize.x * 650.0, _MainTex_TexelSize.y * 650.0);
                radUV = clamp(radUV, _MainTex_TexelSize.xy * 2.0, float2(0.028, 0.028));

                // 4 symmetric opposing directions (8 taps total at half-res)
                static const float2 dirs[4] = {
                    float2(1.00, 0.00),
                    float2(0.00, 1.00),
                    float2(0.707, 0.707),
                    float2(-0.707, 0.707)
                };

                float ang = frac(sin(dot(uv * _MainTex_TexelSize.zw, float2(12.9898, 78.233))) * 43758.5453) * 3.14159;
                float sa = sin(ang), ca = cos(ang);
                float2x2 rot = float2x2(ca, -sa, sa, ca);

                float bias = 0.035 + eyeZ * 0.0035;
                float maxRange = max(_AORadius * 2.2, 0.4);
                float occ = 0.0;

                [unroll] for (int k = 0; k < 4; k++)
                {
                    float ring = (k == 0 || k == 1) ? 0.55 : 1.05;
                    float2 off = mul(rot, dirs[k]) * radUV * ring;

                    float zA = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, saturate(uv + off)));
                    float zB = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, saturate(uv - off)));

                    // Opposing-pair depth difference: flat sloped surfaces cancel out (dzA + dzB ≈ 0), concave corners add up!
                    float dzA = eyeZ - zA;
                    float dzB = eyeZ - zB;
                    float wA = smoothstep(maxRange, _AORadius * 0.20, abs(dzA));
                    float wB = smoothstep(maxRange, _AORadius * 0.20, abs(dzB));
                    float pairSum = (dzA * wA + dzB * wB) * 0.5;
                    occ += saturate((pairSum - bias) / max(_AORadius * 0.75, 0.15));
                }

                float ao = saturate(1.0 - (occ / 4.0) * _AOStrength * 1.45);
                return fixed4(ao, ao, ao, 1.0);
            }
            ENDCG
        }

        // Pass 3: Final Composite (Half-Res SSAO + Pyramid Bloom + ACES Filmic + Split Toning)
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment fragComposite
            #include "UnityCG.cginc"

            sampler2D _MainTex, _BloomTex, _AOTex;
            float _Exposure, _Contrast, _BloomIntensity, _Vignette, _AOStrength, _IsLinear;

            float3 ACESFilm(float3 x)
            {
                float a = 2.51, b = 0.03, c = 2.43, d = 0.59, e = 0.14;
                return saturate((x * (a * x + b)) / (x * (c * x + d) + e));
            }

            fixed4 fragComposite(v2f_img i) : SV_Target
            {
                float2 uv = i.uv;
                float3 col = tex2D(_MainTex, uv).rgb;
                if (_IsLinear < 0.5) col = pow(max(col, 0.0), 2.2);

                if (_AOStrength > 0.001)
                {
                    float ao = tex2D(_AOTex, uv).r;
                    float lumaRaw = dot(col, float3(0.2126, 0.7152, 0.0722));
                    col *= lerp(ao, 1.0, smoothstep(0.6, 1.8, lumaRaw));
                }

                float3 bloom = tex2D(_BloomTex, uv).rgb;
                col += bloom * _BloomIntensity;

                col *= _Exposure;
                col = ACESFilm(col);

                float luma = dot(col, float3(0.2126, 0.7152, 0.0722));
                col *= lerp(float3(0.93, 0.98, 1.05), float3(1.04, 0.99, 0.92), smoothstep(0.12, 0.78, luma));
                col = saturate(0.18 * pow(max(col / 0.18, 0.0), _Contrast));

                float2 d = uv - 0.5;
                col *= 1.0 - dot(d, d) * _Vignette * 2.0;

                if (_IsLinear < 0.5) col = pow(max(col, 0.0), 1.0 / 2.2);
                return fixed4(col, 1.0);
            }
            ENDCG
        }
    }
}
