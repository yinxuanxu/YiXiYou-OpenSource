Shader "Zaomeng/Cloud Bank" {
 Properties { _Color ("Tint", Color) = (0.8,0.87,0.92,0.55) }
 SubShader {
 Tags {"Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True"}
 Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
 Pass {
 CGPROGRAM
 #pragma vertex vert_img
 #pragma fragment frag
 #include "UnityCG.cginc"
 fixed4 _Color;
 fixed4 frag(v2f_img i):SV_Target {
     float2 p=i.uv*2-1;
     float wave=sin(p.x*7+_Time.y*.21)*.12+sin(p.x*15-_Time.y*.32)*.06;
     float envelope=saturate(1-dot(float2(p.x,(p.y-wave)*1.22),float2(p.x,(p.y-wave)*1.22)));
     fixed4 color=_Color;
     color.a*=envelope*envelope;
     return color;
 }
 ENDCG
 }
 }
}
