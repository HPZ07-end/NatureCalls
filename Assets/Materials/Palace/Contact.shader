Shader "NatureCalls/Palace/Contact"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-20" "RenderType"="Transparent" }
        Pass
        {
            Blend DstColor Zero
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Vertex { float4 position : POSITION; float2 uv : TEXCOORD0; };
            struct Pixel { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };
            Pixel vert(Vertex input)
            {
                Pixel output;
                output.position = TransformObjectToHClip(input.position.xyz);
                output.uv = input.uv * 2 - 1;
                return output;
            }
            half4 frag(Pixel input) : SV_Target
            {
                float2 p = input.uv;
                half occlusion = 1 - smoothstep(.04,1,dot(p,p));
                return half4(1 - half3(.34,.39,.42)*occlusion,1);
            }
            ENDHLSL
        }
    }
}
