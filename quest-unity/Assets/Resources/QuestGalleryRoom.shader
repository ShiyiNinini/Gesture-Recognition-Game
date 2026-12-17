Shader "Quest/GalleryRoom" {
 Properties { _Color("Color",Color)=(1,1,1,1) _Surface("Surface: oak/fabric/stone/plaster/emissive",Float)=0 }
 SubShader {
  Tags { "RenderType"="Opaque" "Queue"="Geometry" }
  Pass {
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "UnityCG.cginc"
   fixed4 _Color;float _Surface;
   struct Attributes {float4 vertex:POSITION;float3 normal:NORMAL;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct Varyings {float4 position:SV_POSITION;float3 normal:TEXCOORD0;float3 local:TEXCOORD1;float3 world:TEXCOORD2;UNITY_VERTEX_OUTPUT_STEREO};
   Varyings vert(Attributes v){Varyings o;UNITY_SETUP_INSTANCE_ID(v);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.position=UnityObjectToClipPos(v.vertex);o.normal=UnityObjectToWorldNormal(v.normal);o.local=v.vertex.xyz;o.world=mul(unity_ObjectToWorld,v.vertex).xyz;return o;}
   float hash(float3 p){return frac(sin(dot(p,float3(127.1,311.7,74.7)))*43758.5453);}
   fixed4 frag(Varyings i):SV_Target {
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float3 n=normalize(i.normal),p=i.local;float grain=1;
    if(_Surface>.5&&_Surface<1.5)grain=.97+.015*sin(p.z*95+sin(p.x*19)*3)+.005*sin(p.z*310);
    if(_Surface>1.5&&_Surface<2.5)grain=.99+.004*sin(p.x*410)*sin(p.z*390)+.006*hash(floor(p*350));
    if(_Surface>2.5&&_Surface<3.5)grain=.985+.008*sin(p.z*35+sin(p.x*17)*2)+.007*hash(floor(p*100));
    if(_Surface>3.5&&_Surface<4.5)grain=.975+.025*hash(floor(p*80));
    float sun=saturate(dot(n,normalize(float3(-.8,.65,-.35))));
    float light=.70+.30*sun;float3 color=_Color.rgb*grain*light;
    color+=float3(.06,.035,.008)*sun;
    if(_Surface>4.5)color=_Color.rgb;
    return fixed4(color,1);
   }
   ENDCG
  }
 }
}
