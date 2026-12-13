Shader "YiXiYou/Carved Hall Surface" {
 Properties { _Color("Surface pigment",Color)=(.3,.3,.3,1) _Grain("Grain scale",Float)=1 _Wood("Wood grain",Range(0,1))=0 _Metallic("Metal",Range(0,1))=0 _Glossiness("Polish",Range(0,1))=.25 }
 SubShader { Tags {"RenderType"="Opaque"} LOD 250
 CGPROGRAM
 #pragma surface surf Standard fullforwardshadows
 #pragma target 3.0
 struct Input {float3 worldPos;};
 fixed4 _Color; half _Wood,_Grain,_Metallic,_Glossiness;
 float hash(float3 p){p=frac(p*.1031);p+=dot(p,p.yzx+33.33);return frac((p.x+p.y)*p.z);}
 float grain(float3 p){
  float3 q=floor(p),f=frac(p);f=f*f*(3-2*f);
  return lerp(lerp(lerp(hash(q),hash(q+float3(1,0,0)),f.x),lerp(hash(q+float3(0,1,0)),hash(q+float3(1,1,0)),f.x),f.y),
  lerp(lerp(hash(q+float3(0,0,1)),hash(q+float3(1,0,1)),f.x),lerp(hash(q+float3(0,1,1)),hash(q+1),f.x),f.y),f.z);}
 void surf(Input IN,inout SurfaceOutputStandard o){
  float3 p=IN.worldPos*float3(1,lerp(1,.15,_Wood),1)*_Grain;
  float v=grain(p)*.53+grain(p*3.4)*.30+grain(p*13.2)*.17;
  float seam=1-smoothstep(.016,.065,abs(grain(p*.42+float3(0,p.y*.9,0))-.47));
  float fleck=smoothstep(.61,.77,v);
  o.Albedo=_Color.rgb*(.58+v*.87-.11*seam)+.42*fleck*lerp(float3(.07,.069,.06),float3(.11,.067,.033),_Wood);
  o.Metallic=_Metallic;o.Smoothness=saturate(_Glossiness+(v-.52)*.22);
 }
 ENDCG
 } Fallback "Standard" }

