Shader "Zaomeng/NineHeaven/Tier1 Paving Seam"
{
    Properties
    {
        _MainTex ("Stone albedo", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _BumpMap ("Stone normal", 2D) = "bump" {}
        _BumpScale ("Normal strength", Float) = 0.96
        _MetallicGlossMap ("Smoothness map", 2D) = "white" {}
        _GlossMapScale ("Smoothness", Float) = 0.27
        _OcclusionMap ("AO", 2D) = "white" {}
        _OcclusionStrength ("AO strength", Range(0,1)) = 0.25
        _TopRect ("Top UV rect (uMin, vMin, uSize, vSize)", Vector) = (0.06, 0.02, 0.88, 0.11)
        _SideRect ("Side UV rect (uMin, vMin, uSize, vSize)", Vector) = (0.06, 0.37, 0.88, 0.12)
        _TileMeters ("Stone slab size in meters (width, depth)", Vector) = (2.8, 0.50, 0, 0)
        _JointWidth ("Joint width in meters", Float) = 0.016
        _JointDarken ("Joint darkening", Range(0,0.6)) = 0.24
        _Stagger ("Row stagger fraction", Float) = 0.0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0
        #include "UnityStandardUtils.cginc"

        sampler2D _MainTex, _BumpMap, _MetallicGlossMap, _OcclusionMap;
        float4 _Color, _TopRect, _SideRect, _TileMeters;
        float _BumpScale, _GlossMapScale, _OcclusionStrength;
        float _JointWidth, _JointDarken, _Stagger;

        struct Input
        {
            float2 uv_MainTex;
            float4 color : COLOR;
        };

        float Hash21(float2 p)
        {
            p = frac(p * float2(123.34, 456.21));
            p += dot(p, p + 45.32);
            return frac(p.x * p.y);
        }

        float2 Mirror01(float2 t)
        {
            return 1.0 - abs(frac(t * 0.5) * 2.0 - 1.0);
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float isTop = step(0.5, IN.color.r);
            float2 metric = IN.uv_MainTex;

            float2 tileSize = max(_TileMeters.xy, float2(0.15, 0.15));
            float row = floor(metric.y / tileSize.y);
            float staggeredX = metric.x + fmod(abs(row), 2.0) * tileSize.x * _Stagger;
            float2 cellCoord = float2(staggeredX / tileSize.x, metric.y / tileSize.y);
            float2 cellId = floor(cellCoord);
            float2 cellLocal = frac(cellCoord);

            float cellRand = Hash21(cellId);

            // Continuous mirrored UV inside the source atlas's top or side strip
            // Avoids hardware derivative spikes at tile borders while matching real stone scale.
            float2 topT = float2(staggeredX / tileSize.x, metric.y / tileSize.y);
            float2 topAtlas = _TopRect.xy + Mirror01(topT) * _TopRect.zw;

            float2 sideT = float2(metric.x / tileSize.x, metric.y / 0.36);
            float2 sideAtlas = _SideRect.xy + Mirror01(sideT) * _SideRect.zw;

            float2 atlasUV = lerp(sideAtlas, topAtlas, isTop);

            float3 albedo = tex2D(_MainTex, atlasUV).rgb * _Color.rgb;
            float3 normal = UnpackScaleNormal(tex2D(_BumpMap, atlasUV), _BumpScale);
            float smooth = tex2D(_MetallicGlossMap, atlasUV).a * _GlossMapScale;
            float ao = lerp(1.0, tex2D(_OcclusionMap, atlasUV).g, _OcclusionStrength);

            // Subtle per-slab tonal variation & dressed masonry joint grooves on top face
            float slabTone = lerp(0.965, 1.035, cellRand);
            float luma = dot(albedo, float3(0.299, 0.587, 0.114));
            float wobble = (luma - 0.5) * 0.008;

            float distX = min(cellLocal.x, 1.0 - cellLocal.x) * tileSize.x;
            float distY = min(cellLocal.y, 1.0 - cellLocal.y) * tileSize.y;
            float edgeDist = min(distX, distY) + wobble;
            float joint = (1.0 - smoothstep(_JointWidth * 0.25, _JointWidth, edgeDist)) * isTop;

            // Gentle bevel normal tilt into joint groove
            float bevelX = (cellLocal.x < 0.5 ? -1.0 : 1.0) * (1.0 - smoothstep(0.0, _JointWidth * 1.4, distX));
            float bevelY = (cellLocal.y < 0.5 ? -1.0 : 1.0) * (1.0 - smoothstep(0.0, _JointWidth * 1.4, distY));
            normal = normalize(normal + float3(bevelX, bevelY, 0.0) * (0.18 * isTop));

            o.Albedo = albedo * lerp(1.0, slabTone, isTop) * (1.0 - joint * _JointDarken);
            o.Normal = normal;
            o.Metallic = 0.0;
            o.Smoothness = smooth * (1.0 - joint * 0.5);
            o.Occlusion = ao * (1.0 - joint * 0.35);
        }
        ENDCG
    }
    FallBack "Diffuse"
}
