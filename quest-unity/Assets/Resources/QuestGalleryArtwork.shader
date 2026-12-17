Shader "Quest/GalleryArtwork" {
 Properties { [PerRendererData] _MainTex("Artwork",2D)="white" {} _RectSize("Size",Vector)=(700,600,0,0) _Radius("Radius",Float)=14 }
 SubShader { Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent"} Blend SrcAlpha OneMinusSrcAlpha Cull Off ZWrite Off
 Pass { HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 TEXTURE2D(_MainTex);SAMPLER(sampler_MainTex);float4 _RectSize;float _Radius;
 struct A {float4 vertex:POSITION;float2 uv:TEXCOORD0;float4 color:COLOR;UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct V {float4 vertex:SV_POSITION;float2 uv:TEXCOORD0;float4 color:COLOR;UNITY_VERTEX_OUTPUT_STEREO};
 V vert(A i){V o;UNITY_SETUP_INSTANCE_ID(i);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.vertex=TransformObjectToHClip(i.vertex.xyz);o.uv=i.uv;o.color=i.color;return o;}
 half4 frag(V i):SV_Target {UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);float2 q=abs((i.uv-.5)*_RectSize.xy)-_RectSize.xy*.5+_Radius;float d=length(max(q,0))+min(max(q.x,q.y),0)-_Radius;float a=1-smoothstep(-.7,.7,d);clip(a-.01);half4 c=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv)*i.color;c.rgb=lerp(c.rgb,half3(1,.93,.8),(1-smoothstep(.5,1.7,-d))*.75);c.a*=a;return c;}
 ENDHLSL }
 }
}
