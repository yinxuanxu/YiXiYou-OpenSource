Shader "Zaomeng/NineHeaven/Tier9 Que Stonework"
{
    Properties
    {
        _MainTex ("Baked color", 2D) = "white" {}
        _BumpMap ("Baked normal", 2D) = "bump" {}
        _OcclusionMap ("Baked occlusion", 2D) = "white" {}
        _Front ("Orthographic facade", 2D) = "black" {}
        _Wood ("Weathered red wood", 2D) = "gray" {}
        _Stone ("Weathered blue stone", 2D) = "gray" {}
        _Roof ("Dark weathered clay", 2D) = "gray" {}
        _DetailNormal ("Stone micro relief", 2D) = "bump" {}
        _Datum ("Relative base, height, left edge, width", Vector) = (0,13,0,24)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma target 3.0
        #pragma surface surf Standard fullforwardshadows
        #include "UnityStandardUtils.cginc"

        sampler2D _MainTex, _BumpMap, _OcclusionMap, _Front, _Wood, _Stone, _Roof, _DetailNormal;
        float4 _Datum;

        struct Input
        {
            float2 uv_MainTex;
            float3 worldPos;
            float3 worldNormal;
            INTERNAL_DATA
        };

        float3 Planar(sampler2D tex, float3 p, float3 w)
        {
            return tex2D(tex,p.zy).rgb*w.x + tex2D(tex,p.xz).rgb*w.y + tex2D(tex,p.xy).rgb*w.z;
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float3 baked=tex2D(_MainTex,IN.uv_MainTex).rgb;
            float3 n=normalize(WorldNormalVector(IN,float3(0,0,1)));
            float3 weights=pow(abs(n),5);
            weights/=max(dot(weights,1),.0001);
            float h=saturate((IN.worldPos.y-unity_ObjectToWorld._m13-_Datum.x)/max(_Datum.y,.01));
            float u=(IN.worldPos.x-unity_ObjectToWorld._m03-_Datum.z)/max(_Datum.w,.01);
            float4 facade=tex2D(_Front,float2(u,h));
            float onFace=smoothstep(.50,.90,-n.z)*facade.a;
            float faceBand=smoothstep(.10,.28,h)*(1-smoothstep(.53,.68,h));
            baked=lerp(baked,facade.rgb,onFace*faceBand*.56);
            float luma=dot(baked,float3(.299,.587,.114));
            float wood=smoothstep(.015,.072,baked.r-baked.g)*
                smoothstep(.17,.34,h)*(1-smoothstep(.51,.60,h));
            float roof=smoothstep(.54,.70,h);
            float gold=smoothstep(.025,.115,baked.r-baked.b)*
                smoothstep(.37,.55,h)*(1-wood);
            float3 stone=Planar(_Stone,IN.worldPos*1.35,weights);
            float3 woodP=Planar(_Wood,IN.worldPos*float3(1.8,.67,1.8),weights);
            float3 tile=Planar(_Roof,IN.worldPos*2.1,weights);
            float3 baseStone=lerp(baked,luma*float3(.99,1.01,1.02),.65);
            float3 mixedStone=lerp(baseStone,stone*lerp(.63,1.14,saturate(luma*2)),.44);
            float3 paint=lerp(baked*float3(.92,.80,.77),woodP*lerp(.65,1.30,saturate(luma*2)),.64);
            float3 tileTint=lerp(baked,luma*float3(.99,.99,.94),.74);
            float3 roofColor=lerp(tileTint,tile*1.35,.48);
            float3 color=lerp(lerp(mixedStone,paint,wood),roofColor,roof);
            color=lerp(color,color*float3(1.12,1.01,.86),gold*.38);
            o.Albedo=color;

            float2 microUV=lerp(IN.worldPos.xy,IN.worldPos.zy,step(abs(n.z),abs(n.x)))*2.8;
            float3 micro=UnpackScaleNormal(tex2D(_DetailNormal,microUV),.22);
            float3 bakedNormal=UnpackScaleNormal(tex2D(_BumpMap,IN.uv_MainTex),.55);
            o.Normal=normalize(float3(bakedNormal.xy+micro.xy,bakedNormal.z));
            o.Metallic=0;
            o.Smoothness=lerp(.15,.26,wood+gold*.5);
            o.Occlusion=lerp(1,tex2D(_OcclusionMap,IN.uv_MainTex).g,.24);
        }
        ENDCG
    }
    FallBack "Diffuse"
}


