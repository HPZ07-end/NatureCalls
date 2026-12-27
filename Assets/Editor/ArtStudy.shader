Shader "Hidden/NatureCalls/ArtStudy" {
Properties { _MainTex("Paint",2D)="white"{} _Tint("Tint",Color)=(1,1,1,1) _Mode("Mode",Float)=0 _Shadow("Shadow",Float)=0 }
SubShader { Tags {"RenderPipeline"="UniversalPipeline"}
Pass {
Cull Off
HLSLPROGRAM
#pragma vertex vert
#pragma fragment frag
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
sampler2D _MainTex;
float4 _Tint;
float _Mode,_Shadow,_Portrait;
struct V { float4 p:SV_POSITION; float2 uv:TEXCOORD0; float3 n:TEXCOORD1; float3 w:TEXCOORD2; };
V vert(float4 pos:POSITION,float3 n:NORMAL,float2 uv:TEXCOORD0){
 V o;
 float3 w=TransformObjectToWorld(pos.xyz);
 if(_Shadow>0){w.xz+=float2(-.68,.32)*w.y*(_Mode==3?.78:_Mode==4?.65:1.);w.y=.003;}
 o.w=w;o.p=TransformWorldToHClip(w);o.n=TransformObjectToWorldNormal(n);o.uv=uv;return o;
}
float4 frag(V i):SV_Target{
 if(_Mode==4 && _Shadow>0)return float4(.68,.73,.72,1);
 if(_Mode==3 && _Shadow>0)return float4(.33,.28,.64,1);
 if(_Shadow>0)return float4(_Mode==2?float3(.24,.16,.55):_Mode==1?float3(.33,.43,.61):float3(.23,.39,.69),1);
 float3 c=tex2D(_MainTex,i.uv).rgb*_Tint.rgb;
 float d=dot(normalize(i.n),normalize(float3(.72,1,-.43)));
 if(_Mode==4){
 float l=smoothstep(-.65,.79,d);
 if(_Portrait>0){
 c=pow(max(c,.001),.78);
 c=lerp(dot(c,float3(.3,.6,.1)).xxx,c,1.19);
 float rim=pow(1-saturate(dot(normalize(i.n),GetWorldSpaceNormalizeViewDir(i.w))),3);
 return float4(saturate(c*lerp(float3(.65,.62,.83),float3(1.17,1.11,1.04),l)+rim*float3(.14,.13,.085)+.016),1);
 }
 return float4(saturate(c*lerp(float3(.73,.66,.8),float3(1.03,1.01,.99),l)+float3(.032,.012,.045)*(1-l)+.045*smoothstep(.85,1.,d)),1);
 }
 if(_Mode==3){
 float l=smoothstep(-.45,.88,d);
 return float4(saturate(c*lerp(float3(.68,.60,.83),float3(1.07,1.03,.99),l)+float3(.042,.018,.07)*(1-l)+.09*smoothstep(.9,1.,d)),1);
 }
 if(_Mode==1){
 c*=.8+.26*saturate(d);
 }else{
 c=round(c*20)/20;
 c*=d>.66?1.00:d>.04?.91:.71;
 if(_Mode==2)c=lerp(dot(c,float3(.3,.6,.1)).xxx,c,1.42)*1.055;
 }
 return float4(saturate(c+.008),1);
}
ENDHLSL
}
}
}
