Shader "Zaomeng/Nai River"
{
    Properties { _Color ("Deep water", Color) = (.028,.065,.075,1)
        _RiverCenter ("Channel center Z", Float) = -196.1
        _HalfWidth ("Channel half width", Float) = 11
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            fixed4 _Color;
            float _RiverCenter, _HalfWidth;
            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 world : TEXCOORD0;
                UNITY_FOG_COORDS(1)
            };
            Varyings vert(appdata_base v)
            {
                Varyings o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                UNITY_TRANSFER_FOG(o,o.position);
                return o;
            }
            float hash(float2 p)
            {
                p = frac(p * float2(.1031,.107));
                p += dot(p,p.yx + 19.19);
                return frac(p.x * p.y * 17.13);
            }
            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f*f*(3-2*f);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),
                            lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
            }
            fixed4 frag(Varyings i) : SV_Target
            {
                float2 p = i.world.xz;
                float bank = abs(p.y - _RiverCenter + (noise(float2(p.x*.24,12))-.5)*1.4);
                float speed = lerp(1.1,.41,smoothstep(_HalfWidth*.45,_HalfWidth,bank));
                float2 q = p - float2(_Time.y * speed,0);
                float warp = noise(q * float2(.43,.69));
                float current = noise(float2(q.x*.72,p.y*3.4+warp*2.3));
                float chop = noise(float2(q.x*2.3,p.y*8.2+warp*3.5));
                float patch = noise(q * float2(.57,.91)+11);
                float glint = smoothstep(.67,.91,current*.66+chop*.34) * smoothstep(.36,.75,patch);
                float wash = smoothstep(_HalfWidth*.79,_HalfWidth,bank)*smoothstep(.58,.86,chop)*patch;
                float3 view = normalize(_WorldSpaceCameraPos-i.world);
                float grazing = pow(1-saturate(view.y),4);
                fixed4 color = fixed4(_Color.rgb*(.65+warp*.70)
                    + float3(.021,.038,.045)*grazing
                    + float3(.11,.20,.22)*(glint+wash*.34),1);
                UNITY_APPLY_FOG(i.fogCoord,color);
                return color;
            }
            ENDCG
        }
    }
}

