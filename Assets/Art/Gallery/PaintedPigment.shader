Shader "NatureCalls/Gallery/Painted Pigment"
{
    Properties
    {
        _BaseColor ("Pigment", Color) = (.53,.24,.11,1)
        _BrushMap ("Paint height", 2D) = "gray" {}
        _Density ("Stroke density", Vector) = (2,3,0,0)
        _Relief ("Stroke relief", Range(0,2)) = .6
        _Glaze ("Wet sheen", Range(0,1)) = .3
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Source blend", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Destination blend", Float) = 0
        [Toggle] _ZWrite ("Write depth", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Name "PaintedPigmentForward"
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BrushMap);
            SAMPLER(sampler_BrushMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float4 _Density;
                half _Relief;
                half _Glaze;
                float4 _BrushMap_TexelSize;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half fog : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.world = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.world);
                output.normal = TransformObjectToWorldNormal(input.normalOS);
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half Height(float2 uv)
            {
                return SAMPLE_TEXTURE2D(_BrushMap,sampler_BrushMap,uv).r;
            }

            half3 Illuminate(Light source, half3 normal, half3 view)
            {
                half diffuse = saturate(dot(normal,source.direction));
                half sheen = pow(saturate(dot(normal,SafeNormalize(source.direction+view))), 25.0) * _Glaze;
                return source.color * (diffuse*.74h + sheen) * source.distanceAttenuation * source.shadowAttenuation;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.world.xz * _Density.xy;
                half tone = Height(uv*.37f);
                half ridge = Height(uv);
                half dx = Height(uv + float2(_BrushMap_TexelSize.x*2,0)) - ridge;
                half dz = Height(uv + float2(0,_BrushMap_TexelSize.y*2)) - ridge;
                half3 normal = SafeNormalize(input.normal + half3(-dx,0,-dz)*_Relief);
                half3 albedo = _BaseColor.rgb * (.72h + .38h*tone + .34h*ridge);
                half3 view = GetWorldSpaceNormalizeViewDir(input.world);
                half3 light = max(SampleSH(normal),half3(.43h,.39h,.36h));
                light += Illuminate(GetMainLight(),normal,view);
                #if defined(_ADDITIONAL_LIGHTS)
                uint count = GetAdditionalLightsCount();
                for (uint index = 0; index < count; index++)
                    light += Illuminate(GetAdditionalLight(index,input.world),normal,view);
                #endif
                return half4(MixFog(albedo*light,input.fog),_BaseColor.a*(.78h+.22h*ridge));
            }
            ENDHLSL
        }
    }
}
