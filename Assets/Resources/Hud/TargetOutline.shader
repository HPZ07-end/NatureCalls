// Screen-space outline of the crosshair target. Pass 0 writes the visible silhouette, pass 1 draws the ring around it.
// Working on the silhouette keeps the line unbroken on hard-edged models, unlike a hull pushed along normals.
Shader "Hidden/NatureCalls/TargetOutline"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off

        Pass
        {
            Name "Silhouette"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            float4 _ContactRegion;
            struct OutlineVertex { float4 position : SV_POSITION; float3 world : TEXCOORD0; };
            OutlineVertex Vert(float3 position : POSITION)
            {
                OutlineVertex o;
                o.world = TransformObjectToWorld(position);
                o.position = TransformWorldToHClip(o.world);
                return o;
            }

            half4 Frag(OutlineVertex input) : SV_Target
            {
                if (_ContactRegion.w > 0)
                    clip(_ContactRegion.w - distance(input.world, _ContactRegion.xyz));
                float4 position = input.position;
                float scene = LinearEyeDepth(SampleSceneDepth(position.xy / _ScaledScreenParams.xy), _ZBufferParams);
                float self = LinearEyeDepth(position.z, _ZBufferParams);
                clip(scene + .02 + self * .01 - self);
                return 1;
            }
            ENDHLSL
        }

        Pass
        {
            Name "Ring"
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            half4 _OutlineColor;

            half Mask(float2 uv) { return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0).r; }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                // Three pixels at 1080p, the same share of the picture at any resolution or render scale.
                float2 radius = _BlitTexture_TexelSize.xy * max(1.5, _BlitTexture_TexelSize.w / 1080.0 * 3.0);
                half near = 0, far = 0;
                for (int i = 0; i < 16; i++)
                {
                    float2 way;
                    sincos(i * (6.2831853 / 16), way.y, way.x);
                    near = max(near, Mask(uv + way * radius * .55));
                    far += Mask(uv + way * radius);
                }
                half ring = max(near, saturate(far * .5));
                return half4(_OutlineColor.rgb, _OutlineColor.a * ring * (1 - Mask(uv)));
            }
            ENDHLSL
        }
    }
}
