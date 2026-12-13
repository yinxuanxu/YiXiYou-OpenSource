Shader "YiXiYou/Lantern Paper" {
    Properties {
        _Color("Paper tint", Color) = (1,0.78,0.5,1)
        _EmissionColor("Emission tint", Color) = (1,0.78,0.5,1)
        _Power("Emission power", Range(0,2)) = 0.45
        _Rim("Edge glow", Range(0,3)) = 1.1
        _Glossiness("Polish", Range(0,1)) = 0.12
    }
    SubShader {
        Tags { "RenderType"="Opaque" } LOD 200
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0
        struct Input { float3 viewDir; float3 worldNormal; };
        fixed4 _Color; fixed4 _EmissionColor;
        half _Power, _Rim, _Glossiness;
        void surf(Input IN, inout SurfaceOutputStandard o) {
            // 灯纸：正对视线偏亮、边缘收亮，形成半透光的纸感，而不是均匀发光板
            float facing = saturate(dot(normalize(IN.worldNormal), normalize(IN.viewDir)));
            float edge = pow(1.0 - facing, 1.6);
            o.Albedo = _Color.rgb * 0.92;
            o.Emission = _EmissionColor.rgb * _Power * (0.72 + _Rim * edge);
            o.Metallic = 0;
            o.Smoothness = _Glossiness;
        }
        ENDCG
    }
    Fallback "Standard"
}
