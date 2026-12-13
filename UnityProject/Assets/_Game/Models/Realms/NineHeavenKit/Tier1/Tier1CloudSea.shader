Shader "Zaomeng/NineHeaven/Tier1 Cloud Sea" {
 SubShader {
  Tags {"Queue"="Transparent-20" "RenderType"="Transparent"}
  Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
  Pass {
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   struct V { float4 clip:SV_POSITION; float3 world:TEXCOORD0; };
   V vert(float4 v:POSITION) {V o;o.clip=UnityObjectToClipPos(v);o.world=mul(unity_ObjectToWorld,v).xyz;return o;}
   float hash(float2 p){return frac(14375.75*sin(dot(p,float2(53.11,97.43))));}
   float noise(float2 p){float2 q=floor(p),f=frac(p);f=f*f*(3-2*f);return lerp(lerp(hash(q),hash(q+float2(1,0)),f.x),lerp(hash(q+float2(0,1)),hash(q+1),f.x),f.y);}
   float cloud(float2 p){float n=0;float a=.55;[unroll] for(int j=0;j<5;j++){n+=a*noise(p);p=2.05*p+float2(7,3);a*=.48;}return n;}
   fixed4 frag(V i):SV_Target {
    float2 p=i.world.xz*.075+float2(_Time.y*.022,i.world.y*.47);
    float n=cloud(p);float rim=cloud(p+float2(-.08,.064))-n;
    float d=length(i.world-_WorldSpaceCameraPos);
    float alpha=smoothstep(.31,.70,n)*smoothstep(9,20,d)*(1-smoothstep(92,124,d));
    return float4(lerp(float3(.56,.65,.73),float3(.96,.95,.91),saturate(n+rim*4))*1.05,alpha);
   }
   ENDCG
  }
 }
}
