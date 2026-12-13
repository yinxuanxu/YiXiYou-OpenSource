Shader "Zaomeng/NineHeaven/Tier1 Cave Stone"
{
    Properties
    {
        _MainTex ("Original albedo", 2D) = "white" {}
        _Color ("Original tint", Color) = (1,1,1,1)
        _BumpMap ("Original normal", 2D) = "bump" {}
        _BumpScale ("Original normal strength", Float) = 1
        _OcclusionMap ("Original AO", 2D) = "white" {}
        _OcclusionStrength ("Original AO strength", Range(0,1)) = 1
        _MetallicGlossMap ("Original smoothness", 2D) = "white" {}
        _GlossMapScale ("Original smoothness scale", Range(0,1)) = 0.3
        [Toggle] _UseOriginal ("Layer on original cave material", Float) = 0
        _ScanColor ("Rock scan albedo", 2D) = "gray" {}
        _ScanHeight ("Rock scan height", 2D) = "gray" {}
        _Scale ("Tiles per meter", Float) = 0.72
        _Relief ("Relief depth in meters", Float) = 0.03
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface Surf Standard fullforwardshadows
        #pragma target 3.0
        #include "UnityCG.cginc"
        #include "UnityStandardUtils.cginc"

        sampler2D _ScanColor, _ScanHeight;
        sampler2D _MainTex, _BumpMap, _OcclusionMap, _MetallicGlossMap;
        float4 _Color;
        float _Scale, _Relief, _UseOriginal, _BumpScale, _OcclusionStrength, _GlossMapScale;

        struct Input
        {
            float2 uv_MainTex;
            float3 worldPos;
            float3 worldNormal;
            INTERNAL_DATA
        };

        float4 Scan(sampler2D map, float3 p, float3 weights)
        {
            return tex2D(map,p.zy)*weights.x + tex2D(map,p.xz)*weights.y
                 + tex2D(map,p.xy)*weights.z;
        }

        void Surf(Input input, inout SurfaceOutputStandard output)
        {
            float3 normal = normalize(WorldNormalVector(input,float3(0,0,1)));
            float3 weights = pow(abs(normal),4);
            weights /= max(dot(weights,float3(1,1,1)),0.001);
            float3 p = input.worldPos * _Scale;
            float3 scan = Scan(_ScanColor,p,weights).rgb;
            float coarse = Scan(_ScanHeight,p,weights).r;
            float fine = Scan(_ScanHeight,p*2.3+float3(0.17,0.51,0.33),weights).r;
            float height = _Relief*(coarse + fine*.12);
            float3 dx = ddx(input.worldPos);
            float3 dy = ddy(input.worldPos);
            float3 crossX = cross(dy,normal);
            float3 crossY = cross(normal,dx);
            float divisor = dot(dx,crossX);
            float3 gradient = (crossX*ddx(height)+crossY*ddy(height))/
                (max(abs(divisor),1e-7)*(divisor<0?-1:1));
            float3 bumped = normalize(normal-gradient);
            float3 tangent = normalize(WorldNormalVector(input,float3(1,0,0)));
            float3 binormal = normalize(WorldNormalVector(input,float3(0,1,0)));
            output.Normal=float3(dot(bumped,tangent),dot(bumped,binormal),dot(bumped,normal));
            float3 wide = Scan(_ScanColor,p*.22+float3(.61,.37,.83),weights).rgb;
            float variation=lerp(.75,1.23,saturate(dot(wide,float3(.299,.587,.114))*1.8));
            float gray = dot(scan,float3(.299,.587,.114));
            float3 stone = lerp(scan,float3(gray,gray,gray),.62)*float3(.97,1.015,1.045);
            float stains = smoothstep(.25,.52,dot(wide,float3(.299,.587,.114)));
            output.Albedo = stone*variation*lerp(float3(.96,.96,.96),float3(.89,.95,.86),stains)*1.05;
            output.Smoothness=lerp(.10,.23,coarse);
            output.Metallic=0;
            if(_UseOriginal>.5)
            {
                float2 uv = input.uv_MainTex;
                float3 original = tex2D(_MainTex,uv).rgb*_Color.rgb;
                float scanLuma = dot(scan,float3(.299,.587,.114));
                float broadLuma = dot(Scan(_ScanColor,p*.25,weights).rgb,float3(.299,.587,.114));
                float wallGrain = clamp((scanLuma-broadLuma)*1.15,-.14,.14);
                float rockFissure = smoothstep(.19,.43,coarse);
                float foot = 1-smoothstep(.06,.63,input.worldPos.y);
                float footShade = lerp(1,.77+.11*rockFissure,foot);
                output.Albedo = original*(1+wallGrain)*footShade;
                float3 originalNormal = UnpackScaleNormal(tex2D(_BumpMap,uv),_BumpScale);
                output.Normal = normalize(float3(originalNormal.xy*.70+output.Normal.xy*.85,originalNormal.z));
                output.Occlusion=lerp(1,tex2D(_OcclusionMap,uv).g,_OcclusionStrength);
                output.Smoothness=tex2D(_MetallicGlossMap,uv).a*_GlossMapScale;
            }
        }
        ENDCG
    }
    FallBack "Diffuse"
}

