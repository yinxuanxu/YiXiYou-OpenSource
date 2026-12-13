Shader "Zaomeng/NineHeaven/Route Sky"
{
 Properties
 {
   _SkyColor ("Sky tint", Color) = (1,1,1,1)
   _HorizonColor ("Horizon tint", Color) = (1,1,1,1)
   _CloudAmount ("Cloud coverage", Range(-0.25,0.4)) = 0
   _Exposure ("Exposure", Range(0.35,1.3)) = 1
 }
 SubShader
 {
  Tags { "Queue"="Background" "RenderType"="Background" }
  Cull Off ZWrite Off
  Pass
  {
   CGPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #include "UnityCG.cginc"
   float4 _SkyColor, _HorizonColor;
   float _Exposure, _CloudAmount;
   struct Interpolators { float4 clip : SV_POSITION; float3 direction : TEXCOORD0; };
   Interpolators Vert(float4 vertex : POSITION)
   {
       Interpolators o;
       o.clip = UnityObjectToClipPos(vertex);
       o.direction = vertex.xyz;
       return o;
   }
   float Hash(float2 p) { return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453); }
   float Noise(float2 p)
   {
       float2 i=floor(p), f=frac(p);
       f=f*f*(3-2*f);
       return lerp(lerp(Hash(i),Hash(i+float2(1,0)),f.x),
                   lerp(Hash(i+float2(0,1)),Hash(i+1),f.x),f.y);
   }
   fixed4 Frag(Interpolators i) : SV_Target
   {
       float3 d=normalize(i.direction);
       float horizon=smoothstep(0,.34,d.y);
       float2 p=d.xz/max(.16,d.y+.21)*3.4;
       float density=Noise(p)*.58+Noise(p*2.15)*.27+Noise(p*4.4)*.15;
       float3 tint=lerp(_HorizonColor.rgb,_SkyColor.rgb,horizon);
       float3 clear=lerp(float3(.64,.69,.73),float3(.28,.37,.48),horizon);
       float3 cloud=lerp(float3(.39,.45,.53),float3(.72,.75,.78),smoothstep(.40,.72,density));
       return float4(lerp(clear,cloud,smoothstep(.34,.71,density+_CloudAmount)*horizon)*tint*_Exposure,1);
   }
   ENDCG
  }
 }
}

