Shader "Zaomeng/FoliageCutout"
{
    Properties
    {
        _Color ("Color Tint", Color) = (1,1,1,1)
        _MainTex ("Foliage Rosette (RGBA)", 2D) = "white" {}
        _BumpMap ("Leaf Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Strength", Range(0, 2.5)) = 0.38
        _Cutoff ("Alpha Cutoff", Range(0.05, 0.95)) = 0.30
        _Glossiness ("Smoothness", Range(0,1)) = 0.12
        _Translucency ("Sun Backlit Translucency", Range(0, 1.0)) = 0.42
        _EdgeFadeMin ("Grazing Blade Fade Start", Range(0.0, 0.5)) = 0.14
        _EdgeFadeMax ("Grazing Blade Fade End", Range(0.1, 0.8)) = 0.36
        _SwayAmp ("Wind Sway Amplitude", Range(0, 0.2)) = 0.045
        _SwaySpeed ("Wind Sway Speed", Range(0, 4.0)) = 1.40
    }
    SubShader
    {
        Tags { "Queue"="AlphaTest" "RenderType"="TransparentCutout" }
        LOD 220
        Cull Off

        CGPROGRAM
        #pragma surface surf FoliageTranslucent alphatest:_Cutoff fullforwardshadows addshadow vertex:vert
        #pragma target 3.0

        half4 LightingFoliageTranslucent (SurfaceOutput s, half3 lightDir, half3 viewDir, half atten)
        {
            // 柔和半兰伯特漫反射 + 自然阴影对比度：既不死黑也不平飘过亮
            half ndotl = dot(s.Normal, lightDir);
            half wrapDiff = saturate(max(ndotl, -ndotl * 0.45) * 0.58 + 0.36);
            half softAtten = lerp(0.48, 1.0, atten);
            half4 c;
            c.rgb = s.Albedo * _LightColor0.rgb * (wrapDiff * softAtten);
            c.a = s.Alpha;
            return c;
        }

        sampler2D _MainTex;
        sampler2D _BumpMap;
        fixed4 _Color;
        half _BumpScale;
        half _Glossiness;
        half _Translucency;
        half _EdgeFadeMin;
        half _EdgeFadeMax;
        half _SwayAmp;
        half _SwaySpeed;

        struct Input
        {
            float2 uv_MainTex;
            float2 uv_BumpMap;
            float4 color : COLOR;
            float3 worldPos;
        };

        void vert (inout appdata_full v)
        {
            // 以蓬团为整体的柔和微风律动（保持立体交叉叶团紧密咬合，边缘轻颤）
            float3 wp = mul(unity_ObjectToWorld, v.vertex).xyz;
            float phase = _Time.y * _SwaySpeed + wp.x * 0.46 + wp.z * 0.39 + wp.y * 0.24;
            float radial = saturate(length(v.texcoord.xy - float2(0.5, 0.5)) * 2.0);
            float weight = 0.35 + 0.65 * radial;
            v.vertex.x += sin(phase) * _SwayAmp * weight;
            v.vertex.z += cos(phase * 0.83) * _SwayAmp * 0.72 * weight;
        }

        void surf (Input IN, inout SurfaceOutput o)
        {
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;

            // 掠射角斜视叶瓣软消隐：夹角小于 ~28° 的扁平斜视卡片自动从外缘向内淡出裁掉，
            // 画面中永远只保留正对镜头的饱满球面花瓣叶簇，彻底消灭侧看“大绿板/刀刃片”！
            #ifndef UNITY_PASS_SHADOWCASTER
            float3 gCross = cross(ddx(IN.worldPos), ddy(IN.worldPos));
            float gLen = length(gCross);
            if (gLen > 1e-5)
            {
                float3 geoN = gCross / gLen;
                float3 worldView = normalize(_WorldSpaceCameraPos - IN.worldPos);
                float edgeView = abs(dot(geoN, worldView));
                c.a *= smoothstep(_EdgeFadeMin, _EdgeFadeMax, edgeView);
            }
            #endif

            // 叠加「蓬团内核压暗 + 树冠高度受光」低饱和温润立体 AO 顶点色
            fixed3 ao = lerp(fixed3(0.62, 0.68, 0.62), fixed3(1.04, 1.02, 0.95), IN.color.rgb);
            o.Albedo = c.rgb * ao;

            // 柔和切线法线叠加到球面统一顶点法线上，呈现自然漫反射体积光影
            fixed3 n = UnpackNormal(tex2D(_BumpMap, IN.uv_BumpMap));
            n.xy *= _BumpScale;
            o.Normal = normalize(n);

            // 夕阳暖金微光次表面透射（彻底去掉荧光绿溢出，贴合云海暮光氛围）
            float3 worldViewDir = normalize(_WorldSpaceCameraPos - IN.worldPos);
            float backlit = pow(saturate(dot(-worldViewDir, normalize(_WorldSpaceLightPos0.xyz))), 2.2);
            float rimLight = 0.15 + backlit * 0.70;
            o.Emission = c.rgb * fixed3(0.95, 0.86, 0.58) * _Translucency * rimLight * IN.color.r;
            o.Alpha = c.a;
        }
        ENDCG
    }
    FallBack "Transparent/Cutout/Diffuse"
}
