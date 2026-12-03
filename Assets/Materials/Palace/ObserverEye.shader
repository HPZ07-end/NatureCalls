Shader "NatureCalls/ObserverEye"
{
    Properties { _Opacity("Opacity",Range(0,1))=0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A {float4 positionOS:POSITION;float2 uv:TEXCOORD0;};
            struct V {float4 positionCS:SV_POSITION;float2 uv:TEXCOORD0;};
            CBUFFER_START(UnityPerMaterial)
            float _Opacity;
            CBUFFER_END
            V vert(A v){V o;o.positionCS=TransformObjectToHClip(v.positionOS.xyz);o.uv=v.uv;return o;}
            half4 frag(V i):SV_Target
            {
                float2 p=(i.uv-.5)*2;
                float outline=abs(p.y)+pow(abs(p.x),1.7);
                float mask=1-smoothstep(.88,1,outline);
                float2 irisP=float2(p.x*1.8,p.y);float r=length(irisP);float a=atan2(irisP.y,irisP.x);
                float fibers=sin(a*78+r*29)*.08+sin(a*147-r*65)*.07;
                float3 color=lerp(float3(.7,.48,.45),float3(.96,.9,.77),1-saturate(outline));
                if(r<.68)color=float3(.13,.32,.22)+fibers+float3(.22,.1,.01)*smoothstep(.6,.15,r);
                if(r<.24)color=float3(.004,.007,.006);
                color+=float3(.6,.6,.55)*(1-smoothstep(.02,.12,length(irisP-float2(-.13,.21))));
                return half4(color,mask*_Opacity);
            }
            ENDHLSL
        }
    }
}
