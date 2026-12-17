Shader "Quest/GalleryGlass" {
 Properties { [PerRendererData] _MainTex("UI Texture",2D)="white" {} _Color("Tint",Color)=(1,1,1,1) _RectSize("Panel size",Vector)=(400,700,0,0) _Radius("Corner radius",Float)=24 _TintAlpha("State alpha",Float)=.08 _Highlight("Gold state",Float)=0 _BodyOpacity("Diffusion opacity",Float)=.72 _FrostLOD("Diffusion mip",Float)=5.3 _BorderPixels("Rim width",Float)=1.7 _RimStrength("Rim light",Float)=.28 _PointerUV("Pointer",Vector)=(.5,.65,0,0) }
 SubShader {
 Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent"}
 Blend SrcAlpha OneMinusSrcAlpha Cull Off ZWrite Off ZTest LEqual
 Pass { HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 TEXTURE2D(_GalleryStableFrost); SAMPLER(sampler_GalleryStableFrost);
 float4x4 _GalleryRoomWorldToLocal;
 float4 _GalleryStableFrost_TexelSize,_Color,_RectSize,_PointerUV;
 float _Radius,_TintAlpha,_Highlight,_BodyOpacity,_FrostLOD,_BorderPixels,_RimStrength;
 struct A {float4 vertex:POSITION;float2 uv:TEXCOORD0;float4 color:COLOR;UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct V {float4 vertex:SV_POSITION;float2 uv:TEXCOORD0;float4 color:COLOR;float3 roomPos:TEXCOORD1;UNITY_VERTEX_OUTPUT_STEREO};
 V vert(A i){V o;UNITY_SETUP_INSTANCE_ID(i);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.vertex=TransformObjectToHClip(i.vertex.xyz);o.roomPos=mul(_GalleryRoomWorldToLocal,float4(TransformObjectToWorld(i.vertex.xyz),1)).xyz;o.uv=i.uv;o.color=i.color*_Color;return o;}
 half4 frag(V i):SV_Target {
  UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
  float2 p=(i.uv-.5)*_RectSize.xy,q=abs(p)-_RectSize.xy*.5+_Radius;
  float sd=length(max(q,0))+min(max(q.x,q.y),0)-_Radius;
  float aa=max(fwidth(sd),.6),coverage=1-smoothstep(-aa,0,sd);
  clip(coverage-.001);
  float fade=saturate(i.color.a/max(_TintAlpha,.001));clip(fade-.001);
  float2 n=sign(p)*normalize(max(q,0)+float2(.0001,.0001));
  if(max(q.x,q.y)<0)n=q.x>q.y?float2(sign(p.x),0):float2(0,sign(p.y));
  float depth=max(-sd,0),lens=exp(-depth/12)*(1-exp(-depth/2));
  // One room-locked projection shared by both eyes; no live screen copies.
  float2 screenUV=.5+i.roomPos.xy/(max(i.roomPos.z,.1)*float2(1.970876,1.108618));
  float2 texel=_GalleryStableFrost_TexelSize.xy;
  // Stable room-space diffusion and mild curved-edge refraction.
  float2 uv=saturate(screenUV+n*lens*texel*5);
  half3 c=SAMPLE_TEXTURE2D_LOD(_GalleryStableFrost,sampler_GalleryStableFrost,uv,_FrostLOD).rgb;
  float2 spread=texel*5;
  c+=SAMPLE_TEXTURE2D_LOD(_GalleryStableFrost,sampler_GalleryStableFrost,saturate(uv+spread),_FrostLOD).rgb;
  c+=SAMPLE_TEXTURE2D_LOD(_GalleryStableFrost,sampler_GalleryStableFrost,saturate(uv-spread),_FrostLOD).rgb;
  c+=SAMPLE_TEXTURE2D_LOD(_GalleryStableFrost,sampler_GalleryStableFrost,saturate(uv+float2(spread.x,-spread.y)),_FrostLOD).rgb;
  c+=SAMPLE_TEXTURE2D_LOD(_GalleryStableFrost,sampler_GalleryStableFrost,saturate(uv+float2(-spread.x,spread.y)),_FrostLOD).rgb;
  c*=.2*.93;
  // A broad soft surface sheen, with a fine AA rim rather than a hard outline.
  float rim=1-smoothstep(max(0,_BorderPixels*aa-aa),_BorderPixels*aa+aa,depth);
  float facing=saturate(dot(n,normalize(float2(-.45,1))));
  float edgeLight=rim*_RimStrength*(.30+.70*facing)+lens*.065*facing;
  c=lerp(c,half3(1,1,1),edgeLight);
  float shine=pow(saturate(1-length((i.uv-_PointerUV.xy)*float2(1.4,1.8))),4)*_Highlight;
  c=lerp(c,half3(1,.66,.28),_Highlight*(.20+shine*.12));
  c+=half3(1,.62,.28)*rim*_Highlight*.06;
  return half4(c,coverage*lerp(_BodyOpacity,.72,rim)*fade);
 }
 ENDHLSL }
 }
}
